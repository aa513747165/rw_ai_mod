using System.Collections.Generic;
using IsekaiDungeons;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>
    /// Boss 血条 HUD（mmt-progression-difficulty-design.md §5.4）：在场 Boss 血条显示在屏幕正上方，
    /// 多只并列竖排最多 5 条，超出末条尾部显示「+N」。追踪键 = MMT_BossRank 缩放 hediff（§5.1），
    /// 未接缩放前以「敌对且 combatPower ≥ BossPool.HudFallbackMinCombatPower」回退识别（高门槛防低段误上血条）。
    /// 视觉移植自 GCF（GiantCreatureFramework，MIT）GiantBossHealthBarHUD 的纯代码绘制方案：
    /// 装甲框体+刻度凹槽+标题牌匾、滞后血条（受击残留缓追）、进场展开/退场收起动画、
    /// 可展开的部位树抽屉（通用化为原版 BodyPart 解剖树，断肢置灰，不再依赖 GCF CompGiantRig）、
    /// 点击血条选中并跳转镜头。绘制走纯 Unity GUI（不进窗口栈、对已有内容零侵入）；
    /// MMT 自有贴图（段位徽章/词缀图标/阶段徽记）在 Textures/UI/BossHud/ 懒加载，缺图逐项回退。
    /// GCF 巨兽的血量百分比：GCF 自身补丁了 SummaryHealthPercent 为同步算法，直接读取即是同步值。
    /// </summary>
    [StaticConstructorOnStartup]
    public class MMT_MapComponent_BossHud : MapComponent
    {
        /// <summary>扫描间隔（tick）。</summary>
        private const int ScanInterval = 60;

        /// <summary>血条健康/词缀快照刷新间隔（tick，按 pawn ID 错峰；避免每个 OnGUI 事件重复扫部位与 hediff）。</summary>
        private const int HealthRefreshTicks = 10;

        /// <summary>最多显示条数。</summary>
        private const int MaxBars = 5;

        // ---- 样式参数（取自 GCF_HealthBar_TopBossClean 默认值）----
        private const float BarWidth = 540f;
        private const float MainBarHeight = 28f;
        private const float SubRowHeight = 24f;
        private const float SubMeterWidth = 164f;
        private const float StackSpacing = 10f;
        private const int MaxVisibleSubRows = 12;
        private const float EnterExpandSeconds = 0.48f;
        private const float ExitCollapseSeconds = 0.40f;
        private const float DrawerToggleSpeed = 12f;
        private const float DamageLagDecayPerSecond = 0.55f;

        private static readonly Color BackgroundColor = new Color(0.075f, 0.082f, 0.100f, 0.94f);
        private static readonly Color DrawerBackgroundColor = new Color(0.068f, 0.075f, 0.092f, 0.93f);
        private static readonly Color BorderColor = new Color(0.580f, 0.500f, 0.340f, 1.00f);
        private static readonly Color LagBarColor = new Color(0.940f, 0.780f, 0.420f, 0.96f);
        private static readonly Color HealthyFillColor = new Color(0.310f, 0.640f, 0.350f, 1.00f);
        private static readonly Color WoundedFillColor = new Color(0.820f, 0.580f, 0.220f, 1.00f);
        private static readonly Color CriticalFillColor = new Color(0.780f, 0.240f, 0.220f, 1.00f);
        private static readonly Color TextColor = new Color(0.970f, 0.955f, 0.910f, 1.00f);

        /// <summary>单条血条的运行时状态（滞后条/展开动画/部位抽屉）。</summary>
        private sealed class BarEntry
        {
            public Pawn Pawn;
            public bool Exiting;
            public float Presence01;
            public bool Expanded;
            public float ExpandAnim01;
            public float HealthPct = 1f;
            public float LagPct = 1f;
            public float CurHp;
            public float MaxHp;
            public int BossRank = -1;
            public string DisplayTitle = "";
            public IMMTBossPhaseHediff PhaseHediff;
            public readonly List<MMT_EliteAffixDef> Affixes = new List<MMT_EliteAffixDef>();
            public Vector2 ScrollPos;
            public readonly List<PartRow> Rows = new List<PartRow>();
        }

        /// <summary>部位树抽屉一行（通用 BodyPartRecord，Depth 由解剖树父子链推导）。</summary>
        private sealed class PartRow
        {
            public BodyPartRecord Part;
            public int Depth;
            public bool IsCore;
            public string Label;
            public float MaxHp = 1f;
            public float Pct = 1f;
            public float Lag = 1f;
            public bool Severed;
        }

        private readonly List<BarEntry> entries = new List<BarEntry>();
        private readonly List<BarEntry> visibleBuffer = new List<BarEntry>();

        // ---- 贴图缓存（缺图静默回退纯色；段位徽章按 rank 5~9 索引 0~4）----
        private static readonly string[] BadgeNames = { "A", "S", "SS", "SSS", "World" };
        private static Texture2D pipTex;
        private static bool pipSearched;
        private static readonly Texture2D[] badgeTex = new Texture2D[5];
        private static readonly bool[] badgeSearched = new bool[5];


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
        private static readonly Dictionary<MMT_EliteAffixDef, Texture2D> affixIconByDef = new Dictionary<MMT_EliteAffixDef, Texture2D>();

        private static Texture2D AffixIcon(MMT_EliteAffixDef affix)
        {
            if (affix == null)
            {
                return null;
            }
            if (!affixIconByDef.TryGetValue(affix, out Texture2D tex))
            {
                string path = "UI/BossHud/" + affix.defName.Replace("MMT_Affix_", "MMT_AffixIcon_");
                tex = ContentFinder<Texture2D>.Get(path, false);
                affixIconByDef[affix] = tex;
            }
            return tex;
        }

        /// <summary>段位色（mmt-boss-tier-design §3：F/E 灰、D/C 绿、B 蓝、A 金、S 橙、SS 红、SSS 紫、世界Boss 彩虹流转；越界回退默认描边色）。</summary>
        private static Color TierColor(int rank)
        {
            switch (rank)
            {
                case 0:
                case 1: return new Color(0.62f, 0.64f, 0.66f);
                case 2:
                case 3: return new Color(0.42f, 0.78f, 0.42f);
                case 4: return new Color(0.38f, 0.60f, 0.95f);
                case 5: return new Color(0.95f, 0.78f, 0.32f);
                case 6: return new Color(0.98f, 0.55f, 0.22f);
                case 7: return new Color(0.92f, 0.28f, 0.24f);
                case 8: return new Color(0.68f, 0.42f, 0.92f);
                case 9: return Color.HSVToRGB(Mathf.Repeat(Time.time * 0.12f, 1f), 0.65f, 0.95f);
                default: return BorderColor;
            }
        }

        public MMT_MapComponent_BossHud(Map map) : base(map)
        {
        }

        /// <summary>生成点即时注册（据点 worker / Boss 召唤器 / 委托挂缩放时调用），避免等扫描窗口。</summary>
        public void Register(Pawn pawn)
        {
            if (pawn != null && FindEntry(pawn) == null)
            {
                EnsureEntry(pawn);
            }
        }

        /// <summary>回退识别：MMT 迷宫层的层主（原 mod DungeonMapComponent.boss）、带 Boss 缩放 hediff，
        /// 或敌对且 combatPower ≥ 回退门槛（§5.4 保守项：维持高门槛，低段 Boss 已由 BossRank hediff 追踪，不走回退）。
        /// 迷宫层主多为野生无派系怪，且 Isekai 位阶倍率不改 kindDef.combatPower，故须按 boss 字段精确识别。</summary>
        private static bool IsBoss(Pawn pawn)
        {
            if (pawn == null)
            {
                return false;
            }
            Map map = pawn.MapHeld ?? pawn.Map;
            if (map != null && MMTMazeBridge.IsMazeMap(map))
            {
                DungeonMapComponent dungeonComp = map.GetComponent<DungeonMapComponent>();
                if (dungeonComp != null && ReferenceEquals(dungeonComp.boss, pawn))
                {
                    return true;
                }
                // 迷宫内血条只认层主：CP≥150 且进入狂暴的普通小怪（含混编高 CP 怪）不再回退误挂 Boss 血条
                return false;
            }
            if (EliteAffixUtil.BossRankOf(pawn) >= 0)
            {
                return true;
            }
            float cp = pawn.kindDef?.combatPower ?? 0f;
            if (cp < BossPool.HudFallbackMinCombatPower)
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

        private BarEntry FindEntry(Pawn pawn)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Pawn == pawn)
                {
                    return entries[i];
                }
            }
            return null;
        }

        /// <summary>建立条目并构建部位树（解剖结构不变，健康数值每帧刷新）。</summary>
        private BarEntry EnsureEntry(Pawn pawn)
        {
            BarEntry entry = FindEntry(pawn);
            if (entry != null)
            {
                if (entry.Exiting && pawn.Spawned && !pawn.Dead)
                {
                    entry.Exiting = false;
                }
                return entry;
            }
            entry = new BarEntry { Pawn = pawn };
            BuildRows(entry);
            UpdateEntryHealth(entry);
            RefreshSnapshotExtras(entry);
            entry.LagPct = entry.HealthPct;
            for (int i = 0; i < entry.Rows.Count; i++)
            {
                entry.Rows[i].Lag = entry.Rows[i].Pct;
            }
            entries.Add(entry);
            return entry;
        }

        /// <summary>按原版解剖树生成部位抽屉行：深度走 parent 链，标签取 customLabel/def.label。</summary>
        private static void BuildRows(BarEntry entry)
        {
            entry.Rows.Clear();
            BodyDef body = entry.Pawn.RaceProps?.body;
            HediffSet hediffSet = entry.Pawn.health?.hediffSet;
            if (body == null || hediffSet == null)
            {
                return;
            }
            List<BodyPartRecord> parts = body.AllParts;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPartRecord part = parts[i];
                if (part?.def == null)
                {
                    continue;
                }
                int depth = 0;
                for (BodyPartRecord p = part.parent; p != null; p = p.parent)
                {
                    depth++;
                }
                float maxHp = Mathf.Max(1f, part.def.GetMaxHealth(entry.Pawn));
                bool missing = hediffSet.PartIsMissing(part);
                float cur = missing ? 0f : Mathf.Clamp(hediffSet.GetPartHealth(part), 0f, maxHp);
                float pct = Mathf.Clamp01(cur / maxHp);
                entry.Rows.Add(new PartRow
                {
                    Part = part,
                    Depth = Mathf.Clamp(depth, 0, 5),
                    IsCore = depth == 0,
                    Label = SafeCapitalizeLabel(!string.IsNullOrWhiteSpace(part.customLabel)
                        ? part.customLabel
                        : part.def.label),
                    MaxHp = maxHp,
                    Pct = pct,
                    Lag = pct,
                    Severed = missing
                });
            }
        }

        /// <summary>刷新主条与部位行的健康快照。血量百分比走原版 SummaryHealthPercent：
        /// 单核心身体 Boss 唯一部件即总血条；GCF 巨兽的 SummaryHealthPercent 已被 GCF 补丁为同步算法。
        /// 部位循环内一次求值同时填充行进度与主条 Cur/Max 数值，避免重复 GetPartHealth/GetMaxHealth。</summary>
        private static void UpdateEntryHealth(BarEntry entry)
        {
            Pawn pawn = entry.Pawn;
            HediffSet hediffSet = pawn?.health?.hediffSet;
            entry.CurHp = 0f;
            entry.MaxHp = 0f;
            if (pawn == null || pawn.Dead || hediffSet == null)
            {
                entry.HealthPct = 0f;
                for (int i = 0; i < entry.Rows.Count; i++)
                {
                    entry.Rows[i].Pct = 0f;
                    entry.Rows[i].Severed = true;
                }
                return;
            }
            entry.HealthPct = pawn.health.summaryHealth.SummaryHealthPercent;
            for (int i = 0; i < entry.Rows.Count; i++)
            {
                PartRow row = entry.Rows[i];
                float maxHp = Mathf.Max(1f, row.Part.def.GetMaxHealth(pawn));
                row.MaxHp = maxHp;
                bool missing = hediffSet.PartIsMissing(row.Part);
                float rawCur = hediffSet.GetPartHealth(row.Part);
                float cur = missing ? 0f : Mathf.Clamp(rawCur, 0f, maxHp);
                row.Pct = Mathf.Clamp01(cur / maxHp);
                row.Severed = missing;
                entry.CurHp += rawCur;
                entry.MaxHp += maxHp;
            }
        }

        /// <summary>刷新段位、词缀、标题与阶段徽记快照（同样 10 tick 一次）。</summary>
        private static void RefreshSnapshotExtras(BarEntry entry)
        {
            Pawn pawn = entry.Pawn;
            entry.BossRank = EliteAffixUtil.BossRankOf(pawn);
            EliteAffixUtil.FillAffixes(pawn, entry.Affixes);
            entry.DisplayTitle = EliteAffixUtil.BuildAffixPrefix(entry.Affixes) + pawn.LabelShortCap;
            entry.PhaseHediff = FindPhaseHediff(pawn);
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            int now = Find.TickManager.TicksGame;
            // 血条快照每 10 tick 按 pawn 错峰刷新一次，OnGUI 只读缓存字段
            for (int i = 0; i < entries.Count; i++)
            {
                BarEntry e = entries[i];
                if (e.Pawn != null && (now + e.Pawn.thingIDNumber) % HealthRefreshTicks == 0)
                {
                    UpdateEntryHealth(e);
                    RefreshSnapshotExtras(e);
                }
            }
            if (now % ScanInterval != 0)
            {
                return;
            }
            // 全图补扫（据点图 pawn 量级 < 200，每 60 tick 一次开销可忽略）；移除走 OnGUI 生命周期
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (!pawn.Dead && !pawn.Downed && FindEntry(pawn) == null && IsBoss(pawn))
                {
                    EnsureEntry(pawn);
                }
            }
        }

        private float lastRealtimeStamp = -1f;

        public override void MapComponentOnGUI()
        {
            base.MapComponentOnGUI();
            if (entries.Count == 0 || Find.CurrentMap != map)
            {
                return;
            }

            // 帧时间：只在 Repaint 事件推进动画
            float now = Time.realtimeSinceStartup;
            float dt = Event.current != null && Event.current.type == EventType.Repaint
                ? (lastRealtimeStamp >= 0f ? Mathf.Clamp(now - lastRealtimeStamp, 0.001f, 0.08f) : 0.016f)
                : 0f;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                lastRealtimeStamp = now;
            }

            GameFont oldFont = Text.Font;
            Color oldColor = GUI.color;
            bool oldWordWrap = Text.WordWrap;
            try
            {
                Text.WordWrap = false;

                // 生命周期推进：死亡/倒地/离场进入退场收起动画，归零后移除
                for (int i = 0; i < entries.Count; i++)
                {
                    BarEntry e = entries[i];
                    bool present = e.Pawn != null && e.Pawn.Spawned && !e.Pawn.Dead && !e.Pawn.Downed && e.Pawn.Map == map;
                    if (!present && !e.Exiting)
                    {
                        e.Exiting = true;
                        e.Expanded = false;
                    }
                    else if (present && e.Exiting)
                    {
                        e.Exiting = false;
                    }

                    if (dt > 0f)
                    {
                        if (!e.Exiting)
                        {
                            e.Presence01 = Mathf.Min(1f, e.Presence01 + dt / Mathf.Max(0.05f, EnterExpandSeconds));
                        }
                        else
                        {
                            e.Presence01 = Mathf.Max(0f, e.Presence01 - dt / Mathf.Max(0.05f, ExitCollapseSeconds));
                        }

                        float lagStep = Mathf.Max(0.10f, DamageLagDecayPerSecond) * dt;
                        e.LagPct = e.LagPct > e.HealthPct
                            ? Mathf.Max(e.HealthPct, e.LagPct - lagStep)
                            : e.HealthPct;

                        if (e.ExpandAnim01 > 0.005f || e.Expanded)
                        {
                            for (int r = 0; r < e.Rows.Count; r++)
                            {
                                PartRow row = e.Rows[r];
                                row.Lag = row.Lag > row.Pct
                                    ? Mathf.Max(row.Pct, row.Lag - lagStep * 1.15f)
                                    : row.Pct;
                            }
                        }

                        e.ExpandAnim01 = Mathf.MoveTowards(e.ExpandAnim01,
                            e.Expanded && !e.Exiting ? 1f : 0f,
                            Mathf.Max(2f, DrawerToggleSpeed) * dt * 0.45f);
                    }

                    if (e.Exiting && e.Presence01 <= 0.001f)
                    {
                        entries.RemoveAt(i--);
                    }
                }
                if (entries.Count == 0)
                {
                    return;
                }

                // 迷雾不可见剔除（退场动画中的条目保留以完成收起）+ 排序：段位高 → HP% 低优先
                List<BarEntry> visible = visibleBuffer;
                visible.Clear();
                foreach (BarEntry e in entries)
                {
                    if (e.Exiting && e.Presence01 > 0.001f)
                    {
                        visible.Add(e);
                    }
                    else if (!e.Exiting && e.Pawn != null && e.Pawn.Spawned && !e.Pawn.Position.Fogged(map))
                    {
                        visible.Add(e);
                    }
                }
                if (visible.Count == 0)
                {
                    return;
                }
                visible.Sort((a, b) =>
                {
                    if (a.BossRank != b.BossRank)
                    {
                        return b.BossRank.CompareTo(a.BossRank);
                    }
                    return a.HealthPct.CompareTo(b.HealthPct);
                });
                int overflow = Mathf.Max(0, visible.Count - MaxBars);

                float centerX = UI.screenWidth * 0.5f;
                float y = TopY();
                int shown = Mathf.Min(visible.Count, MaxBars);
                for (int i = 0; i < shown; i++)
                {
                    y += DrawBar(visible[i], centerX, y, overflow > 0 && i == shown - 1 ? overflow : 0) + StackSpacing;
                }
            }
            finally
            {
                GUI.color = oldColor;
                Text.Font = oldFont;
                Text.WordWrap = oldWordWrap;
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }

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

        /// <summary>血量填充色：健康绿 / 受伤黄 / 濒死红三段（GCF EvaluateFillColor 移植）。</summary>
        private static Color EvaluateFillColor(float pct)
        {
            if (pct <= 0.001f)
            {
                return new Color(0.36f, 0.16f, 0.16f, 1f);
            }
            if (pct < 0.35f)
            {
                return CriticalFillColor;
            }
            if (pct < 0.72f)
            {
                return WoundedFillColor;
            }
            return HealthyFillColor;
        }

        /// <summary>标题文字解析（首字母大写，不暴露内部字段名）。</summary>
        private static string SafeCapitalizeLabel(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }
            string trimmed = raw.Trim();
            char first = trimmed[0];
            if (char.IsLower(first))
            {
                return char.ToUpperInvariant(first) + trimmed.Substring(1);
            }
            return trimmed;
        }

        /// <summary>绘制单条血条（GCF DrawSingleBossBar 移植 + MMT 段位徽章/词缀图标/世界 Boss 徽记/HP 数值）。
        /// 返回占用总高度（含部位抽屉）。</summary>
        private float DrawBar(BarEntry entry, float centerX, float startY, int overflow)
        {
            float unfold = EaseOutCubic(entry.Presence01);
            float alpha = Mathf.Clamp01(entry.Presence01 * 1.25f);
            float fillReveal = entry.Presence01 < 0.999f
                ? EaseOutCubic(Mathf.Clamp01((entry.Presence01 - 0.16f) / 0.84f))
                : 1f;

            float totalW = Mathf.Min(BarWidth, UI.screenWidth - 100f);
            totalW = Mathf.Round(totalW);
            if (((int)totalW & 1) != 0)
            {
                totalW += 1f;
            }
            float barH = MainBarHeight;
            bool isSelected = entry.Pawn != null && Find.Selector != null && Find.Selector.IsSelected(entry.Pawn);
            string displayTitle = entry.DisplayTitle;

            // ---- 布局：标题牌匾在上，血条槽居中，右侧展开按钮 ----
            float axisX = Mathf.Round(centerX);
            float titleH = barH >= 22f ? 26f : 19f;
            float titleW = Mathf.Round(totalW + 24f);
            if (((int)titleW & 1) != 0)
            {
                titleW += 1f;
            }
            Rect titleRect = new Rect(axisX - titleW * 0.5f, startY, titleW, titleH);
            float barY = startY + titleH + 6f;
            float trackW = Mathf.Max(32f, Mathf.Round(totalW * unfold));
            if (((int)trackW & 1) != 0)
            {
                trackW += 1f;
            }
            Rect trackRect = new Rect(axisX - trackW * 0.5f, barY, trackW, barH);
            bool hasBtn = entry.Rows.Count > 0;
            bool showBtnNow = hasBtn && unfold > 0.85f;
            float btnW = Mathf.Max(26f, barH);
            Rect btnRect = new Rect(trackRect.xMax + 7f, barY, btnW, barH);

            int bossRank = entry.BossRank;
            Color tierBorder = bossRank >= 0 ? TierColor(bossRank) : BorderColor;
            Color activeBorder = isSelected
                ? new Color(Mathf.Min(1f, tierBorder.r + 0.22f), Mathf.Min(1f, tierBorder.g + 0.22f),
                    Mathf.Min(1f, tierBorder.b + 0.22f), tierBorder.a)
                : tierBorder;
            Color brightTrim = Color.Lerp(activeBorder, new Color(1f, 0.94f, 0.78f, 1f), 0.38f);

            // ---- 1. 标题牌匾 + 中轴分隔线 ----
            if (!string.IsNullOrEmpty(displayTitle))
            {
                Text.Font = barH >= 22f ? GameFont.Medium : GameFont.Small;
                // 锚点须在投影绘制前设好（GCF 原版顺序）：否则投影按 UpperLeft 画到牌匾左上，变成重影副标题
                Text.Anchor = TextAnchor.MiddleCenter;
                float plaqueHalfW = Mathf.Min(trackW * 0.40f, Mathf.Max(68f, Text.CalcSize(displayTitle).x * 0.5f + 24f));
                plaqueHalfW = Mathf.Round(plaqueHalfW);
                Rect plaqueRect = new Rect(axisX - plaqueHalfW, titleRect.y + 1f, plaqueHalfW * 2f,
                    Mathf.Max(12f, titleRect.height - 2f));
                Widgets.DrawBoxSolid(plaqueRect, new Color(0.045f, 0.050f, 0.068f, 0.68f * alpha));

                GUI.color = new Color(0f, 0f, 0f, 0.86f * alpha);
                Widgets.Label(new Rect(titleRect.x + 1f, titleRect.y + 1f, titleRect.width, titleRect.height), displayTitle);
                GUI.color = new Color(TextColor.r, TextColor.g, TextColor.b, TextColor.a * alpha);
                Widgets.Label(titleRect, displayTitle);
                Text.Anchor = TextAnchor.UpperLeft;

                DrawSymmetricTitleDivider(axisX, barY - 3f, trackW, false, activeBorder, brightTrim, alpha);

                // 词缀图标紧随牌匾右侧（最多 4 个防超宽）
                List<MMT_EliteAffixDef> affixes = entry.Affixes;
                int tagCount = Mathf.Min(affixes.Count, 4);
                float iconSize = titleRect.height - 8f;
                float cursor = plaqueRect.xMax + 4f;
                for (int i = 0; i < tagCount && cursor + iconSize <= UI.screenWidth - 10f; i++)
                {
                    Rect icon = new Rect(cursor, titleRect.y + 4f, iconSize, iconSize);
                    Texture2D affixTex = AffixIcon(affixes[i]);
                    if (affixTex != null)
                    {
                        GUI.color = new Color(1f, 1f, 1f, alpha);
                        GUI.DrawTexture(icon, affixTex);
                    }
                    else
                    {
                        Widgets.DrawBoxSolid(icon, WithAlpha(affixes[i].AffixColor, alpha));
                    }
                    cursor += iconSize + 2f;
                }
            }

            // ---- 2. 装甲框体 + 滞后血条 + 分层填充 + 刻度凹槽 ----
            DrawArmoredBossBarCasing(trackRect, BackgroundColor, activeBorder, brightTrim, false, alpha);

            float inset = 3f;
            Rect well = new Rect(trackRect.x + inset, trackRect.y + inset,
                Mathf.Max(0f, trackRect.width - inset * 2f), Mathf.Max(2f, barH - inset * 2f));
            float dispPct = Mathf.Clamp01(entry.HealthPct * fillReveal);
            float dispLag = Mathf.Clamp01(entry.LagPct * fillReveal);
            float lagW = Mathf.Round(well.width * dispLag);
            float curW = Mathf.Round(well.width * dispPct);
            if (lagW > curW && lagW > 0.5f)
            {
                Widgets.DrawBoxSolid(new Rect(well.x, well.y, lagW, well.height), WithAlpha(LagBarColor, alpha));
                Widgets.DrawBoxSolid(new Rect(well.x, well.y, lagW, Mathf.Max(1f, Mathf.Round(well.height * 0.30f))),
                    WithAlpha(Color.Lerp(LagBarColor, Color.white, 0.35f), alpha));
            }
            if (curW > 0.5f)
            {
                DrawLayeredHealthFill(new Rect(well.x, well.y, curW, well.height),
                    EvaluateFillColor(entry.HealthPct), dispPct, alpha);
            }

            DrawSymmetricScaleNotches(trackRect, well, axisX, activeBorder, brightTrim, false, alpha);

            // ---- 3. HP 具体数值居中（当前/上限 按部位求和；括号附汇总百分比；末条附 +N）----
            if (unfold > 0.45f)
            {
                float curHp = entry.CurHp, maxHp = entry.MaxHp;
                string hpText = maxHp > 0f
                    ? Mathf.RoundToInt(curHp).ToString("N0") + " / " + Mathf.RoundToInt(maxHp).ToString("N0")
                        + "  (" + (dispPct * 100f).ToString("F0") + "%)"
                    : (dispPct * 100f).ToString("F0") + "%";
                if (overflow > 0)
                {
                    hpText += "  +" + overflow;
                }
                Text.Font = barH >= 22f ? GameFont.Small : GameFont.Tiny;
                GUI.color = new Color(0f, 0f, 0f, 0.88f * alpha);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(new Rect(trackRect.x + 1f, trackRect.y + 1f, trackRect.width, trackRect.height), hpText);
                GUI.color = new Color(TextColor.r, TextColor.g, TextColor.b, alpha);
                Widgets.Label(trackRect, hpText);
                Text.Anchor = TextAnchor.UpperLeft;
            }

            // ---- 4. 段位徽章叠左端盖（无段位/缺图时不画，不留色块）----
            if (unfold > 0.5f)
            {
                Texture2D badge = BadgeForRank(bossRank);
                if (badge != null)
                {
                    float badgeSize = barH * 1.45f;
                    Rect badgeRect = new Rect(trackRect.x - badgeSize * 0.5f,
                        trackRect.y + (barH - badgeSize) * 0.5f, badgeSize, badgeSize);
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    GUI.DrawTexture(badgeRect, badge);
                }

                // ---- 5. 阶段徽记叠右端盖（任意 IMMTBossPhaseHediff：世界 Boss 与通用段位 Boss 通吃；缺图回退文本）----
                IMMTBossPhaseHediff phaseHediff = entry.PhaseHediff;
                if (phaseHediff != null)
                {
                    float pipSize = barH * 1.45f;
                    Rect pip = new Rect(trackRect.xMax - pipSize * 0.5f,
                        trackRect.y + (barH - pipSize) * 0.5f, pipSize, pipSize);
                    Texture2D pipTexNow = PipTex;
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    if (pipTexNow != null)
                    {
                        GUI.DrawTexture(pip, pipTexNow);
                    }
                    Text.Font = GameFont.Tiny;
                    ShadowLabel(pip, pipTexNow != null ? phaseHediff.CurrentPhase.ToString() : "P" + phaseHediff.CurrentPhase,
                        TextAnchor.MiddleCenter);
                }
            }

            // ---- 6. 点击血条选中并跳转镜头 ----
            if (!entry.Exiting && entry.Pawn != null && entry.Pawn.Spawned &&
                !entry.Pawn.Position.Fogged(map) && Widgets.ButtonInvisible(trackRect))
            {
                Find.Selector?.ClearSelection();
                Find.Selector?.Select(entry.Pawn, playSound: true, forceDesignatorDeselect: false);
                CameraJumper.TryJump(entry.Pawn);
            }

            // ---- 7. 右侧展开/收起按钮（有部位行时显示）----
            if (showBtnNow)
            {
                float btnAlpha = Mathf.Clamp01((unfold - 0.85f) / 0.15f) * alpha;
                DrawArmoredExpandButton(btnRect, entry.Expanded, Mouse.IsOver(btnRect),
                    BackgroundColor, activeBorder, brightTrim, barH, btnAlpha);
                if (Widgets.ButtonInvisible(btnRect))
                {
                    entry.Expanded = !entry.Expanded;
                    SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                }
            }

            float usedHeight = (barY - startY) + barH;

            // ---- 8. 可展开的部位树抽屉（解剖层级缩进、断肢置灰、超行滚动）----
            if (entry.ExpandAnim01 > 0.005f && !entry.Exiting && entry.Rows.Count > 0)
            {
                int visibleRowCap = Mathf.Max(3, MaxVisibleSubRows);
                float rowH = SubRowHeight;
                float padV = 6f;
                float contentH = entry.Rows.Count * rowH;
                bool needsScroll = entry.Rows.Count > visibleRowCap;
                float maxDrawerInnerH = Mathf.Min(contentH, visibleRowCap * rowH);
                float fullDrawerH = padV * 2f + maxDrawerInnerH;
                float curDrawerH = Mathf.Round(fullDrawerH * EaseOutCubic(entry.ExpandAnim01));

                float panelX = axisX - totalW * 0.5f;
                float drawerY = barY + barH + 4f;
                Rect clipRect = new Rect(panelX, drawerY, totalW, curDrawerH);

                GUI.BeginGroup(clipRect);
                try
                {
                    Rect localPanelRect = new Rect(0f, 0f, totalW, fullDrawerH);
                    DrawSolidBoxWithBorder(localPanelRect, DrawerBackgroundColor, activeBorder);
                    DrawSolidBoxOutline(localPanelRect.ContractedBy(1f), new Color(0.03f, 0.035f, 0.045f, 0.92f));
                    DrawCornerBrackets(localPanelRect, brightTrim, len: 9f, thickness: 2f);

                    Rect listOuter = new Rect(4f, padV, Mathf.Max(0f, totalW - 8f), maxDrawerInnerH);
                    float viewW = needsScroll ? Mathf.Max(0f, listOuter.width - 16f) : listOuter.width;
                    Rect viewRect = new Rect(0f, 0f, viewW, contentH);

                    if (needsScroll)
                    {
                        Widgets.BeginScrollView(listOuter, ref entry.ScrollPos, viewRect);
                    }
                    else
                    {
                        GUI.BeginGroup(listOuter);
                    }
                    try
                    {
                        Text.Font = rowH >= 22f ? GameFont.Small : GameFont.Tiny;
                        ComputeSubPartRowLayout(totalW, needsScroll, rowH, depth: 0,
                            out _, out _, out float meterX, out float meterW, out float pctLabelW);
                        float subBarH = rowH >= 22f ? 11f : 7f;
                        float subInnerH = subBarH - 2f;
                        const float elbowOffset = 7f;
                        const float elbowTickW = 5f;

                        for (int r = 0; r < entry.Rows.Count; r++)
                        {
                            PartRow row = entry.Rows[r];
                            bool severed = row.Severed || row.Pct <= 0.001f;

                            float ry = r * rowH;
                            if ((r & 1) == 1)
                            {
                                Widgets.DrawBoxSolid(new Rect(0f, ry, viewW, rowH), new Color(1f, 1f, 1f, 0.025f));
                            }

                            ComputeSubPartRowLayout(totalW, needsScroll, rowH, row.Depth,
                                out float labelX, out float nameW, out _, out _, out _);

                            // 层级肘线（父链缩进左侧的 ├ 形引导线）
                            if (row.Depth > 0)
                            {
                                float elbowX = labelX - elbowOffset;
                                float midY = ry + rowH * 0.5f;
                                Color lineCol = severed
                                    ? new Color(0.55f, 0.36f, 0.36f, 0.42f)
                                    : WithAlpha(activeBorder, 0.58f);
                                Widgets.DrawBoxSolid(new Rect(elbowX, ry + 2f, 1f, rowH * 0.5f - 1f), lineCol);
                                Widgets.DrawBoxSolid(new Rect(elbowX, midY, elbowTickW, 1f), lineCol);
                            }

                            Text.Anchor = TextAnchor.MiddleLeft;
                            GUI.color = severed
                                ? new Color(0.60f, 0.63f, 0.66f, 0.46f)
                                : (row.IsCore
                                    ? new Color(0.98f, 0.94f, 0.84f, 0.98f)
                                    : new Color(0.90f, 0.92f, 0.94f, 0.94f));
                            if (nameW > 1f)
                            {
                                Widgets.Label(new Rect(labelX, ry, nameW, rowH), row.Label);
                            }

                            float my = Mathf.Round(ry + (rowH - subBarH) * 0.5f);
                            Rect subTrack = new Rect(meterX, my, meterW, subBarH);
                            DrawSolidBoxWithBorder(subTrack,
                                new Color(0.11f, 0.125f, 0.15f, 0.96f),
                                severed ? new Color(0.51f, 0.27f, 0.27f, 0.52f) : WithAlpha(activeBorder, 0.72f));

                            if (!severed)
                            {
                                float subInnerW = Mathf.Max(0f, meterW - 2f);
                                float subLagW = Mathf.Round(subInnerW * Mathf.Clamp01(row.Lag));
                                float subCurW = Mathf.Max(1f, Mathf.Round(subInnerW * Mathf.Clamp01(row.Pct)));
                                if (subLagW > subCurW)
                                {
                                    Widgets.DrawBoxSolid(new Rect(meterX + 1f, my + 1f, subLagW, subInnerH), LagBarColor);
                                }
                                DrawLayeredHealthFill(new Rect(meterX + 1f, my + 1f, subCurW, subInnerH),
                                    EvaluateFillColor(row.Pct), row.Pct, 1f);
                            }

                            Text.Anchor = TextAnchor.MiddleRight;
                            GUI.color = severed
                                ? new Color(0.81f, 0.38f, 0.36f, 0.86f)
                                : new Color(0.88f, 0.89f, 0.92f, 0.92f);
                            Rect pctRect = new Rect(meterX + meterW + 2f, ry, Mathf.Max(0f, pctLabelW - 4f), rowH);
                            Widgets.Label(pctRect, Mathf.RoundToInt(row.Pct * 100f) + "%");
                        }
                    }
                    finally
                    {
                        if (needsScroll)
                        {
                            Widgets.EndScrollView();
                        }
                        else
                        {
                            GUI.EndGroup();
                        }
                    }
                }
                finally
                {
                    GUI.EndGroup();
                }

                usedHeight += 4f + curDrawerH;
            }

            GUI.color = Color.white;
            return usedHeight;
        }

        /// <summary>查找 pawn 身上的阶段化 hediff（IMMTBossPhaseHediff 接口：世界 Boss / 通用段位 Boss 通吃）。</summary>
        private static IMMTBossPhaseHediff FindPhaseHediff(Pawn pawn)
        {
            HediffSet hediffSet = pawn?.health?.hediffSet;
            if (hediffSet == null)
            {
                return null;
            }
            List<Hediff> hediffs = hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is IMMTBossPhaseHediff phaseHediff)
                {
                    return phaseHediff;
                }
            }
            return null;
        }

        /// <summary>缓出三次方（GCF EaseOutCubic 移植）。</summary>
        private static float EaseOutCubic(float t)
        {
            float u = 1f - Mathf.Clamp01(t);
            return 1f - u * u * u;
        }

        /// <summary>子部位行布局：缩进标签 + 右侧小血条 + 百分比列（GCF ComputeSubPartRowLayout 移植）。</summary>
        private static void ComputeSubPartRowLayout(
            float totalW,
            bool needsScroll,
            float rowH,
            int depth,
            out float labelX,
            out float nameW,
            out float meterX,
            out float meterW,
            out float pctLabelW)
        {
            float listOuterW = Mathf.Max(0f, totalW - 6f);
            float viewW = needsScroll ? Mathf.Max(0f, listOuterW - 16f) : listOuterW;
            pctLabelW = rowH >= 22f ? 46f : 38f;
            float meterW2 = Mathf.Min(SubMeterWidth, viewW * 0.38f);
            meterW = meterW2;
            meterX = viewW - pctLabelW - meterW - 6f;
            float baseLeftX = 10f;
            float indentStep = 12f;
            labelX = baseLeftX + Mathf.Max(0, depth) * indentStep;
            nameW = Mathf.Max(0f, meterX - labelX - 4f);
        }

        /// <summary>标题下中轴分隔线：外圈细线 + 内圈亮线 + 两翼端点 + 中轴楔钉（GCF 移植）。</summary>
        private static void DrawSymmetricTitleDivider(
            float axisX, float ruleY, float curTrackW, bool compactMode,
            Color baseBorderCol, Color brightTrimCol, float alpha)
        {
            float outerHalfW = Mathf.Round(curTrackW * 0.42f);
            float innerHalfW = Mathf.Round(curTrackW * 0.22f);
            if (outerHalfW < 16f)
            {
                return;
            }
            Widgets.DrawBoxSolid(new Rect(axisX - outerHalfW, ruleY, outerHalfW * 2f, 1f),
                WithAlpha(baseBorderCol, 0.62f * alpha));
            Widgets.DrawBoxSolid(new Rect(axisX - innerHalfW, ruleY, innerHalfW * 2f, 1f),
                WithAlpha(brightTrimCol, 0.92f * alpha));

            float finialW = compactMode ? 3f : 4f;
            Widgets.DrawBoxSolid(new Rect(axisX - outerHalfW, ruleY - 1f, finialW, 2f), WithAlpha(brightTrimCol, 0.82f * alpha));
            Widgets.DrawBoxSolid(new Rect(axisX + outerHalfW - finialW, ruleY - 1f, finialW, 2f), WithAlpha(brightTrimCol, 0.82f * alpha));

            float keyHalf = compactMode ? 2f : 3f;
            Widgets.DrawBoxSolid(new Rect(axisX - keyHalf, ruleY - 1f, keyHalf * 2f, 3f), WithAlpha(brightTrimCol, 0.96f * alpha));
        }

        /// <summary>装甲框体：纯代码绘制（端盖+描边+括号，GCF 移植）。</summary>
        private static void DrawArmoredBossBarCasing(
            Rect trackRect, Color bgCol, Color borderCol, Color brightTrimCol, bool compactMode, float alpha)
        {
            if (!compactMode && trackRect.height >= 20f)
            {
                float capH = Mathf.Max(8f, trackRect.height - 8f);
                float capY = Mathf.Round(trackRect.y + (trackRect.height - capH) * 0.5f);
                Color capFill = WithAlpha(Color.Lerp(bgCol, borderCol, 0.35f), alpha);
                Color capBorder = WithAlpha(brightTrimCol, 0.88f * alpha);
                DrawSolidBoxWithBorder(new Rect(trackRect.x - 3f, capY, 3f, capH), capFill, capBorder);
                DrawSolidBoxWithBorder(new Rect(trackRect.xMax, capY, 3f, capH), capFill, capBorder);
            }

            DrawSolidBoxWithBorder(trackRect, WithAlpha(bgCol, alpha), WithAlpha(borderCol, alpha));

            if (!compactMode && trackRect.height >= 20f)
            {
                DrawSolidBoxOutline(trackRect.ContractedBy(1f), new Color(0.03f, 0.035f, 0.045f, 0.92f * alpha));
                DrawSolidBoxOutline(trackRect.ContractedBy(2f), WithAlpha(Color.Lerp(bgCol, borderCol, 0.42f), 0.72f * alpha));
                Rect wellBg = trackRect.ContractedBy(3f);
                Widgets.DrawBoxSolid(wellBg, new Color(0.045f, 0.050f, 0.062f, 0.95f * alpha));
                Widgets.DrawBoxSolid(new Rect(wellBg.x, Mathf.Round(wellBg.center.y), wellBg.width, 1f),
                    new Color(1f, 1f, 1f, 0.04f * alpha));
            }

            DrawCornerBrackets(trackRect, WithAlpha(brightTrimCol, 0.95f * alpha),
                len: compactMode ? 5f : 9f, thickness: compactMode ? 1f : 2f);
        }

        /// <summary>分层血量填充：底色 + 顶部提亮带 + 1px 高光 + 底部压暗带 + 右缘发光（GCF 移植）。</summary>
        private static void DrawLayeredHealthFill(Rect fillRect, Color baseFillCol, float pct01, float alpha)
        {
            if (fillRect.width <= 0.5f || fillRect.height <= 0.5f)
            {
                return;
            }
            Widgets.DrawBoxSolid(fillRect, WithAlpha(baseFillCol, alpha));

            float h = fillRect.height;
            if (h >= 5f)
            {
                float topBandH = Mathf.Max(2f, Mathf.Round(h * 0.34f));
                Widgets.DrawBoxSolid(new Rect(fillRect.x, fillRect.y, fillRect.width, topBandH),
                    WithAlpha(Color.Lerp(baseFillCol, Color.white, 0.25f), alpha));
                Widgets.DrawBoxSolid(new Rect(fillRect.x, fillRect.y, fillRect.width, 1f),
                    WithAlpha(Color.Lerp(baseFillCol, Color.white, 0.44f), 0.88f * alpha));
                float botBandH = Mathf.Max(1f, Mathf.Round(h * 0.26f));
                Widgets.DrawBoxSolid(new Rect(fillRect.x, fillRect.yMax - botBandH, fillRect.width, botBandH),
                    WithAlpha(Color.Lerp(baseFillCol, Color.black, 0.30f), alpha));
            }

            if (pct01 > 0.01f && pct01 < 0.995f && fillRect.width >= 3f)
            {
                Color edgeGlow = Color.Lerp(baseFillCol, new Color(1f, 0.96f, 0.82f, 1f), 0.52f);
                Widgets.DrawBoxSolid(new Rect(fillRect.xMax - 2f, fillRect.y, 2f, h), WithAlpha(edgeGlow, 0.92f * alpha));
            }
        }

        /// <summary>刻度凹槽：中轴 50% 楔钉 + 25%/75% 四分之一刻度（GCF 移植）。</summary>
        private static void DrawSymmetricScaleNotches(
            Rect trackRect, Rect wellRect, float axisX,
            Color borderCol, Color brightTrimCol, bool compactMode, float alpha)
        {
            if (wellRect.width < 80f)
            {
                return;
            }
            float centerTickH = compactMode ? 2f : 3f;
            Color centerCol = WithAlpha(brightTrimCol, 0.92f * alpha);
            Widgets.DrawBoxSolid(new Rect(axisX - 1f, trackRect.y, 2f, centerTickH), centerCol);
            Widgets.DrawBoxSolid(new Rect(axisX - 1f, trackRect.yMax - centerTickH, 2f, centerTickH), centerCol);
            Widgets.DrawBoxSolid(new Rect(axisX, wellRect.y, 1f, wellRect.height), new Color(0f, 0f, 0f, 0.24f * alpha));

            if (!compactMode && wellRect.width >= 180f)
            {
                float qOffset = Mathf.Round(wellRect.width * 0.25f);
                float leftQX = axisX - qOffset;
                float rightQX = axisX + qOffset;
                Color qTickCol = WithAlpha(borderCol, 0.80f * alpha);
                Color qLineCol = new Color(0f, 0f, 0f, 0.18f * alpha);

                Widgets.DrawBoxSolid(new Rect(leftQX, wellRect.y, 1f, 2f), qTickCol);
                Widgets.DrawBoxSolid(new Rect(leftQX, wellRect.yMax - 2f, 1f, 2f), qTickCol);
                Widgets.DrawBoxSolid(new Rect(leftQX, wellRect.y + 2f, 1f, wellRect.height - 4f), qLineCol);

                Widgets.DrawBoxSolid(new Rect(rightQX, wellRect.y, 1f, 2f), qTickCol);
                Widgets.DrawBoxSolid(new Rect(rightQX, wellRect.yMax - 2f, 1f, 2f), qTickCol);
                Widgets.DrawBoxSolid(new Rect(rightQX, wellRect.y + 2f, 1f, wellRect.height - 4f), qLineCol);
            }
        }

        /// <summary>装甲展开按钮：[+]/[-] 字形（GCF 移植）。</summary>
        private static void DrawArmoredExpandButton(
            Rect btnRect, bool expanded, bool hovered,
            Color baseBgCol, Color borderCol, Color brightTrimCol, float barH, float btnAlpha)
        {
            Color btnBg = expanded
                ? new Color(0.18f, 0.19f, 0.23f, 0.96f * btnAlpha)
                : (hovered
                    ? new Color(0.14f, 0.16f, 0.20f, 0.96f * btnAlpha)
                    : WithAlpha(baseBgCol, btnAlpha));
            Color outerBorder = expanded || hovered
                ? WithAlpha(brightTrimCol, btnAlpha)
                : WithAlpha(borderCol, btnAlpha);

            DrawSolidBoxWithBorder(btnRect, btnBg, outerBorder);
            if (btnRect.width >= 22f)
            {
                DrawSolidBoxOutline(btnRect.ContractedBy(1f), new Color(0.03f, 0.035f, 0.045f, 0.90f * btnAlpha));
                DrawCornerBrackets(btnRect, WithAlpha(brightTrimCol, 0.92f * btnAlpha), len: 4f, thickness: 1f);
            }

            Color glyphCol = expanded || hovered
                ? new Color(1.00f, 0.96f, 0.84f, btnAlpha)
                : new Color(0.92f, 0.93f, 0.95f, btnAlpha);
            float gcx = Mathf.Round(btnRect.center.x);
            float gcy = Mathf.Round(btnRect.center.y);
            float armHalf = barH >= 22f ? 5f : 3.5f;
            float stroke = barH >= 22f ? 2f : 1.4f;
            Widgets.DrawBoxSolid(new Rect(gcx - armHalf, gcy - stroke * 0.5f, armHalf * 2f, stroke), glyphCol);
            if (!expanded)
            {
                Widgets.DrawBoxSolid(new Rect(gcx - stroke * 0.5f, gcy - armHalf, stroke, armHalf * 2f), glyphCol);
            }
        }

        private static void DrawSolidBoxOutline(Rect rect, Color border)
        {
            if (rect.width <= 1f || rect.height <= 1f)
            {
                return;
            }
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width, 1f), border);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), border);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 1f, rect.height), border);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), border);
        }

        private static void DrawCornerBrackets(Rect rect, Color col, float len, float thickness)
        {
            if (rect.width < len * 2f + 2f || rect.height < len * 2f + 2f)
            {
                return;
            }
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, len, thickness), col);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, thickness, len), col);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - len, rect.y, len, thickness), col);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - thickness, rect.y, thickness, len), col);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.yMax - thickness, len, thickness), col);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.yMax - len, thickness, len), col);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - len, rect.yMax - thickness, len, thickness), col);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - thickness, rect.yMax - len, thickness, len), col);
        }

        private static Color WithAlpha(Color c, float alphaMul)
        {
            return new Color(c.r, c.g, c.b, c.a * alphaMul);
        }

        private static void DrawSolidBoxWithBorder(Rect rect, Color fill, Color border)
        {
            Widgets.DrawBoxSolid(rect, fill);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width, 1f), border);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), border);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 1f, rect.height), border);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), border);
        }
    }
}
