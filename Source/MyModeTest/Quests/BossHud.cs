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

            // 框体贴图 512×64（8:1），按等比定高，避免拉伸压扁
            float width = 464f;
            float x = (UI.screenWidth - width) / 2f;
            float y = TopY();
            float step = width * FrameTexHeight / FrameTexWidth + 6f;
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            int shown = Mathf.Min(visible.Count, MaxBars);
            for (int i = 0; i < shown; i++)
            {
                DrawBar(visible[i], x, y, width, overflow > 0 && i == shown - 1 ? overflow : 0);
                y += step;
            }
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        /// <summary>框体贴图资源宽高比（512×64）。</summary>
        private const float FrameTexWidth = 512f;
        private const float FrameTexHeight = 64f;

        /// <summary>血条顶端 Y：避开顶部殖民者头像栏（取其所有条目底端 + 间距；栏隐藏/无条目时贴屏幕顶）。</summary>
        private static float TopY()
        {
            ColonistBar colonistBar = Find.ColonistBar;
            if (colonistBar != null && colonistBar.DrawLocs.Count > 0)
            {
                float bottom = 0f;
                foreach (Vector2 loc in colonistBar.DrawLocs)
                {
                    bottom = Mathf.Max(bottom, loc.y);
                }
                // Size 已含头像 + 名字标签（48×scale），再加组框外扩与间距
                return bottom + colonistBar.Size.y + 10f;
            }
            return 8f;
        }

        /// <summary>带黑色投影的文字（深色框体上白字可读性）。</summary>
        private static void ShadowLabel(Rect rect, string text, TextAnchor anchor)
        {
            Text.Anchor = anchor;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            Widgets.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text);
            GUI.color = Color.white;
            Widgets.Label(rect, text);
            Text.Anchor = TextAnchor.UpperLeft;
        }

        /// <summary>按部位求和的具体血量（原版只有汇总百分比；Boss 血条要显示数值）。</summary>
        private static void GetHpNumbers(Pawn pawn, out float cur, out float max)
        {
            cur = 0f;
            max = 0f;
            BodyDef body = pawn.RaceProps?.body;
            if (body == null)
            {
                return;
            }
            HediffSet hediffSet = pawn.health.hediffSet;
            List<BodyPartRecord> parts = body.AllParts;
            for (int i = 0; i < parts.Count; i++)
            {
                max += parts[i].def.GetMaxHealth(pawn);
                cur += hediffSet.GetPartHealth(parts[i]);
            }
        }

        /// <summary>绘制单条血条：HP 填充铺满框体内槽，名称+词缀图标居左、数值居右叠在槽上，
        /// 段位徽章叠左盖帽、世界 Boss 阶段徽记叠右盖帽，框体最后盖顶（边框压住填充溢出的边角）。
        /// 内槽比例按 512×64 框体实测：透明内腔 x 38..473、y 17..47。</summary>
        private void DrawBar(Pawn pawn, float x, float y, float width, int overflow)
        {
            float height = width * FrameTexHeight / FrameTexWidth;
            Rect bar = new Rect(x, y, width, height);
            // 框体缺席时回退暗色底
            if (FrameTex == null)
            {
                Widgets.DrawBoxSolid(bar, new Color(0f, 0f, 0f, 0.6f));
            }
            // ---- HP 内槽（略大于透明内腔，溢出部分由最后盖顶的框体边框压住，保证 100% 时真正填满）----
            float hp = pawn.health.summaryHealth.SummaryHealthPercent;
            Rect slot = new Rect(bar.x + bar.width * 0.07f, bar.y + height * 0.25f,
                bar.width * 0.86f, height * 0.5f);
            Widgets.DrawBoxSolid(slot, new Color(0.08f, 0f, 0f, 0.8f));
            if (hp > 0f)
            {
                Rect fill = new Rect(slot.x, slot.y, slot.width * hp, slot.height);
                Widgets.DrawBoxSolid(fill, new Color(0.55f, 0.05f, 0.05f, 1f));
                // 上半提亮模拟渐变
                Widgets.DrawBoxSolid(new Rect(fill.x, fill.y, fill.width, fill.height / 2f),
                    new Color(0.85f, 0.2f, 0.15f, 0.9f));
            }
            // ---- 段位徽章叠左盖帽（无段位/缺图时不画，不留色块）----
            int rank = EliteAffixUtil.BossRankOf(pawn);
            Texture2D badge = BadgeForRank(rank);
            float textLeft = slot.x + 8f;
            if (badge != null)
            {
                float badgeSize = height * 0.95f;
                Rect badgeRect = new Rect(bar.x + bar.width * 0.037f - badgeSize / 2f,
                    bar.y + (height - badgeSize) / 2f, badgeSize, badgeSize);
                GUI.DrawTexture(badgeRect, badge);
                textLeft = Mathf.Max(textLeft, badgeRect.xMax + 2f);
            }
            float textRight = slot.xMax - 6f;
            // ---- 名称（词缀前缀 + 物种名）居左叠在槽上 ----
            string name = EliteAffixUtil.AffixPrefix(pawn) + pawn.LabelShortCap;
            Hediff_MMTWorldBoss worldBoss = pawn.health?.hediffSet?.GetFirstHediffOfDef(
                DefDatabase<HediffDef>.GetNamedSilentFail("MMT_WorldBoss")) as Hediff_MMTWorldBoss;
            Text.Font = GameFont.Small;
            ShadowLabel(new Rect(textLeft, slot.y, textRight - textLeft, slot.height), name, TextAnchor.MiddleLeft);
            // ---- 词缀图标紧随名称右侧（最多 4 个防超宽）----
            List<MMT_EliteAffixDef> affixes = EliteAffixUtil.AffixesOf(pawn);
            int tagCount = Mathf.Min(affixes.Count, 4);
            float iconSize = slot.height - 8f;
            float cursor = textLeft + Text.CalcSize(name).x + 6f;
            for (int i = 0; i < tagCount && cursor + iconSize <= textRight - 150f; i++)
            {
                Rect icon = new Rect(cursor, slot.y + 4f, iconSize, iconSize);
                Texture2D affixTex = AffixIcon(affixes[i]);
                if (affixTex != null)
                {
                    GUI.DrawTexture(icon, affixTex);
                }
                else
                {
                    Widgets.DrawBoxSolid(icon, affixes[i].AffixColor);
                }
                cursor += iconSize + 2f;
            }
            // ---- HP 具体数值居右（当前/上限 按部位求和；括号附原版汇总百分比）----
            GetHpNumbers(pawn, out float curHp, out float maxHp);
            string hpText = maxHp > 0f
                ? Mathf.RoundToInt(curHp).ToString("N0") + " / " + Mathf.RoundToInt(maxHp).ToString("N0")
                    + "  (" + (hp * 100f).ToString("F0") + "%)"
                : (hp * 100f).ToString("F0") + "%";
            if (overflow > 0)
            {
                hpText += "  +" + overflow;
            }
            ShadowLabel(new Rect(textLeft, slot.y, textRight - textLeft, slot.height), hpText, TextAnchor.MiddleRight);
            // ---- 世界 Boss 阶段徽记叠右盖帽（缺图回退文本）----
            if (worldBoss != null)
            {
                float pipSize = height * 0.62f;
                Rect pip = new Rect(bar.x + bar.width * 0.963f - pipSize / 2f,
                    bar.y + (height - pipSize) / 2f, pipSize, pipSize);
                Texture2D pipTexNow = PipTex;
                if (pipTexNow != null)
                {
                    GUI.DrawTexture(pip, pipTexNow);
                }
                ShadowLabel(pip, pipTexNow != null ? worldBoss.CurrentPhase.ToString() : "P" + worldBoss.CurrentPhase,
                    TextAnchor.MiddleCenter);
            }
            // ---- 框体贴图盖在最上层（内部透明，HP 与文字透出；边框压住填充溢出）----
            if (FrameTex != null)
            {
                GUI.DrawTexture(bar, FrameTex);
            }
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
