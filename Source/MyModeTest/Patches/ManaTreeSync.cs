using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 历练树 MO 镜像的状态同步（mmt-mo-magic-panel-design.md §六，最终设计「一棵树，两种渲染」）：
    // PawnProgress 是唯一真源，MO 树窗口里的 MMTGeneral 树只是主数据的另一种渲染，禁止反向双写。
    // 五个补丁全部只作用于 affinity==MMTGeneral 的被动节点（4 个法术节点走 MO 原生 5 级体系，不拦截）：
    // 1. CompManaCore.LevelOf(tree,node) postfix：「已学」显示读 PawnProgress.unlockedTalents；
    // 2. MagicTree.CostOf(node) postfix：学习费用显示 = 映射表 cost（而非 MO 被动统一价）；
    // 3. MagicTree.StageFor(node) postfix：历练被动不吃 MO 魔核阶位门禁（恒 0，阶位是法术的体系）；
    // 4. CompManaCore.Learn(tree,node) prefix：学习动作改道 TalentTreeUtil.Unlock
    //    （扣历练池、挂 Hediff、moAffinity 节点触发 GrantAffinity），跳过 MO 原逻辑；
    // 5. Window_MagicTree.Panel() postfix：详情面板补 MMT 节点名与描述（MO 小被动原本无名无描述）。
    // 树为纯树+全向上结构（生成器硬校验），MO 原生 Open() 规则与 MMT 邻接规则等价，无需另打可达性补丁。

    public static class ManaTreeSync
    {
        private static bool patched;
        private static FieldInfo nodeIdField;
        private static FieldInfo nodeSpellField;
        private static FieldInfo treeAffinityField;
        private static FieldInfo windowTreeField;
        // Window_MagicTree 私有嵌套类 PanelText 的字段缓存（首次使用时惰性解析）
        private static bool panelTextResolved;
        private static FieldInfo ptNode, ptName, ptDesc, ptContentH, ptRowLabel;

        /// <summary>桥探测成功才挂载；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null || !ManaOdysseyBridge.Available)
            {
                return;
            }
            try
            {
                Type coreType = ManaOdysseyBridge.CoreType;
                Type treeType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Core.MagicTree");
                Type nodeType = treeType?.GetNestedType("Node");
                Type windowType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Hud.Window_MagicTree");
                if (treeType == null || nodeType == null || windowType == null)
                {
                    Log.Warning("[myModeTest] 历练树同步：MO MagicTree/Window_MagicTree 未找到（版本变动？），跳过。");
                    return;
                }
                nodeIdField = AccessTools.Field(nodeType, "id");
                nodeSpellField = AccessTools.Field(nodeType, "spell");
                treeAffinityField = AccessTools.Field(treeType, "affinity");
                windowTreeField = AccessTools.Field(windowType, "tree");
                MethodInfo levelOf = AccessTools.Method(coreType, "LevelOf", new[] { treeType, nodeType });
                MethodInfo costOf = AccessTools.Method(treeType, "CostOf");
                MethodInfo stageFor = AccessTools.Method(treeType, "StageFor");
                MethodInfo learn = AccessTools.Method(coreType, "Learn", new[] { treeType, nodeType });
                MethodInfo panel = AccessTools.Method(windowType, "Panel");
                if (nodeIdField == null || nodeSpellField == null || treeAffinityField == null || windowTreeField == null
                    || levelOf == null || costOf == null || stageFor == null || learn == null || panel == null)
                {
                    Log.Warning("[myModeTest] 历练树同步：MO 成员探测不完整（版本变动？），跳过。");
                    return;
                }
                harmony.Patch(levelOf, postfix: new HarmonyMethod(typeof(ManaTreeSync), nameof(LevelOfPostfix)));
                harmony.Patch(costOf, postfix: new HarmonyMethod(typeof(ManaTreeSync), nameof(CostOfPostfix)));
                harmony.Patch(stageFor, postfix: new HarmonyMethod(typeof(ManaTreeSync), nameof(StageForPostfix)));
                harmony.Patch(learn, prefix: new HarmonyMethod(typeof(ManaTreeSync), nameof(LearnPrefix)));
                harmony.Patch(panel, postfix: new HarmonyMethod(typeof(ManaTreeSync), nameof(PanelPostfix)));
                patched = true;
                Log.Message("[myModeTest] 历练树 MO 镜像状态同步已挂载（主数据=PawnProgress）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 历练树同步补丁失败：" + e);
            }
        }

        // —— 内部工具 ——

        /// <summary>是否 MMTGeneral 树的被动节点（法术节点走 MO 原生，不拦截）。</summary>
        private static bool IsMmtPassive(object tree, object node)
        {
            if (tree == null || node == null)
            {
                return false;
            }
            return treeAffinityField.GetValue(tree) as string == ManaOdysseyBridge.GeneralTreeKey
                && nodeSpellField.GetValue(node) == null;
        }

        private static string IdOf(object node)
        {
            return nodeIdField.GetValue(node) as string;
        }

        private static TalentNodeRecord RecordOf(object node)
        {
            string id = IdOf(node);
            return id == null ? null : TalentTreeUtil.GeneralTree?.Node(id);
        }

        // —— 补丁 ——

        /// <summary>已学显示：MMTGeneral 被动的等级 = PawnProgress 解锁状态（0/1）。</summary>
        private static void LevelOfPostfix(object __instance, object tree, object n, ref int __result)
        {
            if (!IsMmtPassive(tree, n))
            {
                return;
            }
            Pawn pawn = (__instance as ThingComp)?.parent as Pawn;
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            MMT_TalentTreeDef def = TalentTreeUtil.GeneralTree;
            TalentNodeRecord rec = RecordOf(n);
            __result = comp != null && def != null && rec != null && TalentTreeUtil.IsUnlocked(comp, def, rec) ? 1 : 0;
        }

        /// <summary>费用显示：MMT 节点用映射表 cost（MO 原生被动统一价不适用）。</summary>
        private static void CostOfPostfix(object n, ref int __result)
        {
            if (n == null || nodeSpellField.GetValue(n) != null)
            {
                return;
            }
            TalentNodeRecord rec = RecordOf(n);
            if (rec != null)
            {
                __result = rec.cost;
            }
        }

        /// <summary>阶位门禁：历练被动恒 0（魔核阶位是法术的体系，不挡天赋）。</summary>
        private static void StageForPostfix(object n, ref int __result)
        {
            if (n == null || nodeSpellField.GetValue(n) != null)
            {
                return;
            }
            if (RecordOf(n) != null)
            {
                __result = 0;
            }
        }

        /// <summary>学习改道：MMTGeneral 被动 → TalentTreeUtil.Unlock（扣历练池/挂 Hediff/亲和觉醒），跳过 MO 原逻辑。</summary>
        private static bool LearnPrefix(object __instance, object tree, object node, ref bool __result)
        {
            if (!IsMmtPassive(tree, node))
            {
                return true;
            }
            __result = false;
            Pawn pawn = (__instance as ThingComp)?.parent as Pawn;
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            MMT_TalentTreeDef def = TalentTreeUtil.GeneralTree;
            TalentNodeRecord rec = RecordOf(node);
            if (comp == null || def == null || rec == null)
            {
                return false;
            }
            __result = TalentTreeUtil.Unlock(comp, def, rec);
            if (__result)
            {
                // Unlock 已直接从历练池扣点；把 ManaPointsBridge 物化进 MO 字段的点数同步为扣后余额，
                // 否则其写回 postfix 会用扣前旧值覆盖历练池
                ManaOdysseyBridge.SpellPointsField?.SetValue(__instance, comp.talentPoints);
            }
            return false;
        }

        /// <summary>详情面板：MMT 节点补中文名与描述（MO 小被动原名称为空、无描述行）。</summary>
        private static void PanelPostfix(object __instance, ref object __result)
        {
            if (__result == null)
            {
                return;
            }
            try
            {
                object tree = windowTreeField.GetValue(__instance);
                if (treeAffinityField.GetValue(tree) as string != ManaOdysseyBridge.GeneralTreeKey)
                {
                    return;
                }
                if (!panelTextResolved)
                {
                    panelTextResolved = true;
                    Type pt = __result.GetType();
                    ptNode = AccessTools.Field(pt, "node");
                    ptName = AccessTools.Field(pt, "name");
                    ptDesc = AccessTools.Field(pt, "desc");
                    ptContentH = AccessTools.Field(pt, "contentH");
                    ptRowLabel = AccessTools.Field(pt, "rowLabel");
                }
                if (ptNode == null || ptName == null || ptDesc == null || ptContentH == null || ptRowLabel == null)
                {
                    return;
                }
                object node = ptNode.GetValue(__result);
                if (node == null || nodeSpellField.GetValue(node) != null)
                {
                    return;
                }
                TalentNodeRecord rec = RecordOf(node);
                if (rec == null)
                {
                    return;
                }
                ptName.SetValue(__result, rec.label);
                List<string> desc = WrapText(rec.description);
                if (desc.Count > 0)
                {
                    ptDesc.SetValue(__result, desc);
                    int rows = (ptRowLabel.GetValue(__result) as System.Collections.ICollection)?.Count ?? 0;
                    ptContentH.SetValue(__result, desc.Count * 26f + 4f + rows * 47f + 14f);
                }
            }
            catch (Exception e)
            {
                Log.WarningOnce("[myModeTest] 历练树详情面板补丁异常：" + e.Message, 0x4d4d5450);
            }
        }

        /// <summary>朴素中文换行（MO 面板约 19 字/行，避免长描述溢出）。</summary>
        private static List<string> WrapText(string text)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return lines;
            }
            const int perLine = 19;
            for (int i = 0; i < text.Length; i += perLine)
            {
                lines.Add(text.Substring(i, Math.Min(perLine, text.Length - i)));
            }
            return lines;
        }
    }
}
