using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫追加投放窗口：向迷宫当前正在探索的层级追加投送人员或物资。
    /// 分页切换「人员 / 物品」，物品支持关键字筛选（名称或 defName）与一键全选筛选结果；
    /// 底部确认栏实时汇总已选人员数与物品堆数，确认后统一折跃到目标层入口落点。
    /// </summary>
    public class Dialog_MazeSupplySend : Window
    {
        private readonly ThingWithComps portal;
        private readonly int targetLayer;
        private readonly Action<List<Pawn>, List<Thing>> onConfirm;

        private readonly List<Pawn> pawnCandidates = new List<Pawn>();
        private readonly List<Thing> itemCandidates = new List<Thing>();
        private readonly HashSet<Pawn> chosenPawns = new HashSet<Pawn>();
        private readonly HashSet<Thing> chosenItems = new HashSet<Thing>();

        private bool itemTab;
        private string search = "";
        private Vector2 scroll;

        private const float RowHeight = 36f;
        // 物品候选极多时限制单帧绘制行数，避免数万堆物品时搜索框输入卡顿
        private const int MaxDrawRows = 600;

        public override Vector2 InitialSize => new Vector2(640f, 660f);

        public Dialog_MazeSupplySend(ThingWithComps portal, int targetLayer,
            Action<List<Pawn>, List<Thing>> onConfirm)
        {
            this.portal = portal;
            this.targetLayer = targetLayer;
            this.onConfirm = onConfirm;
            doCloseX = true;
            doCloseButton = false;
            closeOnClickedOutside = true;
            forcePause = true;
            absorbInputAroundWindow = true;

            Map portalMap = portal?.Map;
            HashSet<Pawn> seenP = new HashSet<Pawn>();
            HashSet<Thing> seenT = new HashSet<Thing>();
            foreach (Map m in Find.Maps)
            {
                if (m == null || !m.IsPlayerHome)
                    continue;
                List<Pawn> pawns = m.mapPawns.FreeColonistsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p != null && !p.Dead && p.Faction == Faction.OfPlayer && seenP.Add(p))
                        pawnCandidates.Add(p);
                }
                List<Thing> items = m.listerThings.AllThings;
                for (int i = 0; i < items.Count; i++)
                {
                    Thing t = items[i];
                    if (t == null || !t.Spawned || t is Corpse
                        || t.def.category != ThingCategory.Item || !seenT.Add(t))
                        continue;
                    itemCandidates.Add(t);
                }
            }
            pawnCandidates.Sort((a, b) =>
            {
                bool am = a.Map == portalMap, bm = b.Map == portalMap;
                if (am != bm)
                    return am ? -1 : 1;
                return string.CompareOrdinal(a.LabelShort, b.LabelShort);
            });
            itemCandidates.Sort((a, b) => string.CompareOrdinal(a.def.defName, b.def.defName));
        }

        private bool MatchesSearch(Thing t)
        {
            if (search.NullOrEmpty())
                return true;
            string q = search.Trim();
            if (q.Length == 0)
                return true;
            return (t.LabelCap.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                || (t.def.defName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public override void DoWindowContents(Rect inRect)
        {
            bool boss = MazeTier.IsBossLayer(targetLayer);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 30f),
                "追加投放至迷宫第 " + targetLayer + " 层" + (boss ? "（BOSS 层）" : ""));
            Text.Font = GameFont.Small;

            // 分页页签（当前页底部画高亮条区分）
            if (!itemTab)
                Widgets.DrawHighlight(new Rect(inRect.x, inRect.y + 36f, 140f, 30f));
            else
                Widgets.DrawHighlight(new Rect(inRect.x + 148f, inRect.y + 36f, 160f, 30f));
            if (Widgets.ButtonText(new Rect(inRect.x, inRect.y + 36f, 140f, 30f),
                "人员（已选 " + chosenPawns.Count + "）"))
                itemTab = false;
            if (Widgets.ButtonText(new Rect(inRect.x + 148f, inRect.y + 36f, 160f, 30f),
                "物品（已选 " + chosenItems.Count + "）"))
                itemTab = true;

            float listTop;
            List<Thing> filtered = null;
            if (!itemTab)
            {
                if (Widgets.ButtonText(new Rect(inRect.x, inRect.y + 74f, 90f, 26f), "全选人员"))
                {
                    for (int i = 0; i < pawnCandidates.Count; i++)
                        chosenPawns.Add(pawnCandidates[i]);
                }
                if (Widgets.ButtonText(new Rect(inRect.x + 96f, inRect.y + 74f, 90f, 26f), "清空人员"))
                    chosenPawns.Clear();
                listTop = inRect.y + 108f;
            }
            else
            {
                search = Widgets.TextField(new Rect(inRect.x, inRect.y + 74f, 230f, 26f), search);
                if (Widgets.ButtonText(new Rect(inRect.x + 238f, inRect.y + 74f, 170f, 26f), "全选筛选结果"))
                {
                    for (int i = 0; i < itemCandidates.Count; i++)
                    {
                        if (MatchesSearch(itemCandidates[i]))
                            chosenItems.Add(itemCandidates[i]);
                    }
                }
                if (Widgets.ButtonText(new Rect(inRect.x + 414f, inRect.y + 74f, 100f, 26f), "清空物品"))
                    chosenItems.Clear();
                listTop = inRect.y + 108f;
            }

            Rect outer = new Rect(inRect.x, listTop, inRect.width, inRect.height - (listTop - inRect.y) - 56f);
            if (!itemTab)
            {
                DrawPawnRows(outer);
            }
            else
            {
                filtered = new List<Thing>();
                for (int i = 0; i < itemCandidates.Count; i++)
                {
                    if (MatchesSearch(itemCandidates[i]))
                        filtered.Add(itemCandidates[i]);
                }
                DrawItemRows(outer, filtered);
            }

            // 底部确认/取消
            float fy = inRect.yMax - 42f;
            int pawnCount = chosenPawns.Count, itemCount = chosenItems.Count;
            Widgets.Label(new Rect(inRect.x, fy + 4f, 300f, 30f),
                "合计：" + pawnCount + " 名人员、" + itemCount + " 堆物品");
            GUI.enabled = (pawnCount + itemCount) > 0;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 290f, fy, 130f, 36f), "立即投放"))
            {
                List<Pawn> ps = new List<Pawn>();
                for (int i = 0; i < pawnCandidates.Count; i++)
                {
                    Pawn p = pawnCandidates[i];
                    if (chosenPawns.Contains(p) && !p.Dead && p.Spawned)
                        ps.Add(p);
                }
                List<Thing> ts = new List<Thing>();
                for (int i = 0; i < itemCandidates.Count; i++)
                {
                    Thing t = itemCandidates[i];
                    if (chosenItems.Contains(t) && t.Spawned)
                        ts.Add(t);
                }
                Close();
                onConfirm?.Invoke(ps, ts);
            }
            GUI.enabled = true;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 145f, fy, 140f, 36f), "取消"))
                Close();
        }

        private void DrawPawnRows(Rect outer)
        {
            Rect view = new Rect(0f, 0f, outer.width - 20f, Mathf.Max(pawnCandidates.Count, 1) * RowHeight);
            Widgets.BeginScrollView(outer, ref scroll, view);
            Map portalMap = portal?.Map;
            Text.Anchor = TextAnchor.MiddleLeft;
            float y = 0f;
            for (int i = 0; i < pawnCandidates.Count; i++)
            {
                Pawn p = pawnCandidates[i];
                Rect row = new Rect(0f, y, view.width, RowHeight);
                if (i % 2 == 1)
                    Widgets.DrawLightHighlight(row);
                if (Mouse.IsOver(row))
                    Widgets.DrawHighlight(row);

                bool c = chosenPawns.Contains(p);
                Widgets.Checkbox(row.x + 4f, row.y + 6f, ref c, 24f);
                if (c)
                    chosenPawns.Add(p);
                else
                    chosenPawns.Remove(p);

                Widgets.ThingIcon(new Rect(row.x + 36f, row.y + 3f, 30f, 30f), p);
                Widgets.Label(new Rect(row.x + 72f, row.y, 180f, row.height), p.LabelShortCap);

                string status = p.Downed ? "（倒地）" : "";
                string mapLabel = p.Map == portalMap ? "本图" : (p.Map?.Parent?.Label ?? "其他地图");
                GUI.color = p.Downed ? new Color(1f, 0.65f, 0.5f) : new Color(0.75f, 0.75f, 0.75f);
                Widgets.Label(new Rect(row.x + 256f, row.y, row.width - 260f, row.height),
                    mapLabel + status);
                GUI.color = Color.white;

                if (Widgets.ButtonInvisible(new Rect(row.x + 32f, row.y, row.width - 32f, row.height)))
                {
                    if (chosenPawns.Contains(p))
                        chosenPawns.Remove(p);
                    else
                        chosenPawns.Add(p);
                }
                y += RowHeight;
            }
            if (pawnCandidates.Count == 0)
                Widgets.Label(new Rect(8f, 8f, view.width - 16f, 28f), "没有可追加派遣的存活殖民者。");
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.EndScrollView();
        }

        private void DrawItemRows(Rect outer, List<Thing> filtered)
        {
            int shown = Mathf.Min(filtered.Count, MaxDrawRows);
            Rect view = new Rect(0f, 0f, outer.width - 20f, Mathf.Max(shown, 1) * RowHeight);
            Widgets.BeginScrollView(outer, ref scroll, view);
            Text.Anchor = TextAnchor.MiddleLeft;
            float y = 0f;
            for (int i = 0; i < shown; i++)
            {
                Thing t = filtered[i];
                Rect row = new Rect(0f, y, view.width, RowHeight);
                if (i % 2 == 1)
                    Widgets.DrawLightHighlight(row);
                if (Mouse.IsOver(row))
                    Widgets.DrawHighlight(row);

                bool c = chosenItems.Contains(t);
                Widgets.Checkbox(row.x + 4f, row.y + 6f, ref c, 24f);
                if (c)
                    chosenItems.Add(t);
                else
                    chosenItems.Remove(t);

                Widgets.ThingIcon(new Rect(row.x + 36f, row.y + 3f, 30f, 30f), t);
                Widgets.Label(new Rect(row.x + 72f, row.y, 270f, row.height),
                    t.LabelCap + " ×" + t.stackCount);

                GUI.color = new Color(0.72f, 0.72f, 0.72f);
                string loc = t.PositionHeld.InBounds(t.Map) ? t.PositionHeld.ToString() : "";
                Widgets.Label(new Rect(row.x + 348f, row.y, row.width - 352f, row.height), loc);
                GUI.color = Color.white;

                if (Widgets.ButtonInvisible(new Rect(row.x + 32f, row.y, row.width - 32f, row.height)))
                {
                    if (chosenItems.Contains(t))
                        chosenItems.Remove(t);
                    else
                        chosenItems.Add(t);
                }
                y += RowHeight;
            }
            if (shown == 0)
                Widgets.Label(new Rect(8f, 8f, view.width - 16f, 28f), "没有匹配的物品堆（可输入名称关键字筛选）。");
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.EndScrollView();

            if (filtered.Count > MaxDrawRows)
            {
                GUI.color = new Color(1f, 0.85f, 0.5f);
                Widgets.Label(new Rect(outer.x, outer.yMax - 2f, outer.width, 22f),
                    "匹配结果共 " + filtered.Count + " 堆，仅显示前 " + MaxDrawRows + " 堆；请用搜索关键字缩小范围（「全选筛选结果」仍作用于全部匹配项）。");
                GUI.color = Color.white;
            }
        }
    }
}
