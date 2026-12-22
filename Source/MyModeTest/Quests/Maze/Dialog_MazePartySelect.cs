using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫传送门派队窗口：勾选要折跃进迷宫的存活己方殖民者。
    /// 候选人为所有己方基地地图上已生成的存活自由殖民者（按所在传送门地图优先排序）；
    /// 用当前已选中的殖民者预勾选，避免旧版"先选殖民者再点传送门"在单选建筑时永远无人的死结。
    /// </summary>
    public class Dialog_MazePartySelect : Window
    {
        private readonly ThingWithComps portal;
        private readonly int targetLayer;
        private readonly Action<List<Pawn>> onConfirm;
        private readonly List<Pawn> candidates = new List<Pawn>();
        private readonly HashSet<Pawn> chosen = new HashSet<Pawn>();
        private Vector2 scroll;

        private const float RowHeight = 36f;

        public override Vector2 InitialSize => new Vector2(580f, 620f);

        public Dialog_MazePartySelect(ThingWithComps portal, int targetLayer,
            IEnumerable<Pawn> preselected, Action<List<Pawn>> onConfirm)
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
            HashSet<Pawn> seen = new HashSet<Pawn>();
            foreach (Map m in Find.Maps)
            {
                if (m == null || !m.IsPlayerHome)
                    continue;
                List<Pawn> pawns = m.mapPawns.FreeColonistsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || p.Dead || p.Faction != Faction.OfPlayer || !seen.Add(p))
                        continue;
                    candidates.Add(p);
                }
            }
            candidates.Sort((a, b) =>
            {
                bool am = a.Map == portalMap, bm = b.Map == portalMap;
                if (am != bm)
                    return am ? -1 : 1;
                return string.CompareOrdinal(a.LabelShort, b.LabelShort);
            });

            if (preselected != null)
            {
                foreach (Pawn p in preselected)
                {
                    if (p != null && candidates.Contains(p))
                        chosen.Add(p);
                }
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            bool boss = MazeTier.IsBossLayer(targetLayer);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 30f),
                "选择进入迷宫的队伍（第 " + targetLayer + " 层" + (boss ? "·BOSS 层" : "") + "）");
            Text.Font = GameFont.Small;

            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(inRect.x, inRect.y + 32f, inRect.width, 24f),
                "勾选要折跃进迷宫的存活殖民者（确认后立即折跃，可随后在门口右键返回阶梯撤回）。");
            GUI.color = Color.white;

            // 快捷选择按钮行
            float by = inRect.y + 60f;
            if (Widgets.ButtonText(new Rect(inRect.x, by, 80f, 28f), "全选"))
            {
                for (int i = 0; i < candidates.Count; i++)
                    chosen.Add(candidates[i]);
            }
            if (Widgets.ButtonText(new Rect(inRect.x + 88f, by, 80f, 28f), "清空"))
                chosen.Clear();
            if (Widgets.ButtonText(new Rect(inRect.x + 176f, by, 140f, 28f), "仅本图非倒地殖民者"))
            {
                chosen.Clear();
                Map pm = portal?.Map;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Pawn p = candidates[i];
                    if (!p.Downed && pm != null && p.Map == pm)
                        chosen.Add(p);
                }
            }

            // 列表区
            Rect outer = new Rect(inRect.x, by + 36f, inRect.width, inRect.height - 140f);
            Rect view = new Rect(0f, 0f, outer.width - 20f, candidates.Count * RowHeight);
            Widgets.BeginScrollView(outer, ref scroll, view);

            Map portalMap2 = portal?.Map;
            Text.Anchor = TextAnchor.MiddleLeft;
            float y = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                Pawn p = candidates[i];
                Rect row = new Rect(0f, y, view.width, RowHeight);
                if (i % 2 == 1)
                    Widgets.DrawLightHighlight(row);
                if (Mouse.IsOver(row))
                    Widgets.DrawHighlight(row);

                bool c = chosen.Contains(p);
                bool prev = c;
                Widgets.Checkbox(row.x + 4f, row.y + 6f, ref c, 24f);
                if (c != prev)
                {
                    if (c)
                        chosen.Add(p);
                    else
                        chosen.Remove(p);
                }

                Widgets.ThingIcon(new Rect(row.x + 36f, row.y + 3f, 30f, 30f), p);
                Widgets.Label(new Rect(row.x + 72f, row.y, 180f, row.height), p.LabelShortCap);

                string status = p.Downed ? "（倒地）" : "";
                string mapLabel = p.Map == portalMap2 ? "本图" : (p.Map?.Parent?.Label ?? "其他地图");
                GUI.color = p.Downed ? new Color(1f, 0.65f, 0.5f) : new Color(0.75f, 0.75f, 0.75f);
                Widgets.Label(new Rect(row.x + 256f, row.y, row.width - 260f, row.height),
                    mapLabel + status);
                GUI.color = Color.white;

                // 点击整行切换勾选（避开左侧勾选框区域，防止重复翻转）
                if (Widgets.ButtonInvisible(new Rect(row.x + 32f, row.y, row.width - 32f, row.height)))
                {
                    if (chosen.Contains(p))
                        chosen.Remove(p);
                    else
                        chosen.Add(p);
                }
                y += RowHeight;
            }
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.EndScrollView();

            if (candidates.Count == 0)
                Widgets.Label(new Rect(inRect.x + 10f, by + 60f, inRect.width - 20f, 30f),
                    "没有可派遣的存活殖民者。");

            // 底部确认/取消
            float fy = inRect.yMax - 42f;
            Widgets.Label(new Rect(inRect.x, fy + 4f, 200f, 30f), "已选 " + chosen.Count + " 人");
            GUI.enabled = chosen.Count > 0;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 290f, fy, 130f, 36f), "折跃进入"))
            {
                List<Pawn> result = new List<Pawn>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (chosen.Contains(candidates[i]) && !candidates[i].Dead)
                        result.Add(candidates[i]);
                }
                Close();
                onConfirm?.Invoke(result);
            }
            GUI.enabled = true;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 145f, fy, 140f, 36f), "取消"))
                Close();
        }
    }
}
