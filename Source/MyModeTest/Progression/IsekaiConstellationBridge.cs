using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IsekaiLeveling;
using IsekaiLeveling.SkillTree;
using IsekaiLeveling.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // 星座特殊节点与历练池统一桥（2026-12-22 起取代旧 MMT 通用历练树）：
    // - 节点注入：1.7/Patches/MMT_Patch_IsekaiConstellation.xml 把 17 个 MO 亲和觉醒（moAffinity）
    //   挂到 Isekai 原生 PassiveTreeDef 对应主题分支末端叶节点外侧（Keystone 外观、叶子、bonuses 为空）；
    //   独立「武术觉醒」节点（G_Martial）已移除，改为解锁任一 MO 亲和节点时同时发放武术觉醒；
    // - 跨树门槛：完全沿用 Isekai 原生规则（主职 Start 11 级解锁，非主职树 Start 需吸收 Star Fragment 星碎片）；
    // - 效果：亲和节点解锁调 ManaOdysseyBridge.GrantAffinity（本体/分歧随机其一、占亲和槽，与旧历练树一致），
    //   成功后同步发放 MMT_Talent_G_Martial hediff（IOK 武术页签放行与体力条门禁凭证，见 MartialBridge），不另收凭证；
    // - 点数池：只认 CompPawnProgress.talentPoints 一个权威池（与 MO 法术点、IOK 洞察点共用），
    //   在 PassiveTreeTracker 读写 availablePoints 的边界做「物化-写回」，并在窗口绘制/CompTickRare 时镜像字段，
    //   原生星点升级发放（OnLevelUp/RetroactiveGrant）对玩家殖民者关闭，避免双份发点；
    // - 洗点回退：已解锁的特殊节点记入 comp.constellationUnlocks 账本（nodeId 列表）；Isekai 洗点（Respec/FullRespec）
    //   原生移除并全额退还节点 cost 到统一历练池，本桥对账本中被洗掉的节点同步回退 MO/IOK 效果：
    //   · MO：移除该节点基础亲和及分歧变异的调和（RevokeNodeAffinity），若法师身份由 MMT 节点首次授予（mmtGrantedMage）
    //     且洗点后已无任何剩余调和，则回退为非法师（DemoteMageIfNoAttuned）；extraSlots 扩槽与已学法术保留；
    //   · IOK：若武术 hediff 为本桥随亲和节点附带授予（mmtGrantedMartial）且已无任何 MO 特殊节点解锁，移除该 hediff
    //     并用 IOK 原生 Respec(seal) 洗掉已开武学学派/招式（洞察经 MartialPointsBridge 并入统一历练池）；Practice 与 martialStageCap 保留。
    // - NPC（非玩家派系或无 CompPawnProgress）不享受 MMT 特殊节点解锁，也不走点池桥。

    /// <summary>特殊星座节点元数据（nodeId 与生成补丁 XML 一一对应）。</summary>
    public sealed class ConstellationSpecialNode
    {
        public string nodeId;
        /// <summary>MO 基础亲和 key（独立武术节点已移除，全部为 MO 亲和节点）。</summary>
        public string moAffinity;
    }

    public static class IsekaiConstellationBridge
    {
        public static readonly IReadOnlyDictionary<string, ConstellationSpecialNode> SpecialNodes =
            new Dictionary<string, ConstellationSpecialNode>
            {
                ["G_MO_Fire"] = new ConstellationSpecialNode { nodeId = "G_MO_Fire", moAffinity = "Fire" },
                ["G_MO_Explosion"] = new ConstellationSpecialNode { nodeId = "G_MO_Explosion", moAffinity = "Explosion" },
                ["G_MO_Lightning"] = new ConstellationSpecialNode { nodeId = "G_MO_Lightning", moAffinity = "Lightning" },
                ["G_MO_Wind"] = new ConstellationSpecialNode { nodeId = "G_MO_Wind", moAffinity = "Wind" },
                ["G_MO_Cloud"] = new ConstellationSpecialNode { nodeId = "G_MO_Cloud", moAffinity = "Cloud" },
                ["G_MO_Ice"] = new ConstellationSpecialNode { nodeId = "G_MO_Ice", moAffinity = "Ice" },
                ["G_MO_Water"] = new ConstellationSpecialNode { nodeId = "G_MO_Water", moAffinity = "Water" },
                ["G_MO_Wood"] = new ConstellationSpecialNode { nodeId = "G_MO_Wood", moAffinity = "Wood" },
                ["G_MO_Earth"] = new ConstellationSpecialNode { nodeId = "G_MO_Earth", moAffinity = "Earth" },
                ["G_MO_Metal"] = new ConstellationSpecialNode { nodeId = "G_MO_Metal", moAffinity = "Metal" },
                ["G_MO_Time"] = new ConstellationSpecialNode { nodeId = "G_MO_Time", moAffinity = "Time" },
                ["G_MO_Star"] = new ConstellationSpecialNode { nodeId = "G_MO_Star", moAffinity = "Star" },
                ["G_MO_Light"] = new ConstellationSpecialNode { nodeId = "G_MO_Light", moAffinity = "Light" },
                ["G_MO_Dark"] = new ConstellationSpecialNode { nodeId = "G_MO_Dark", moAffinity = "Dark" },
                ["G_MO_Death"] = new ConstellationSpecialNode { nodeId = "G_MO_Death", moAffinity = "Death" },
                ["G_MO_Blood"] = new ConstellationSpecialNode { nodeId = "G_MO_Blood", moAffinity = "Blood" },
                ["G_MO_AntiMagic"] = new ConstellationSpecialNode { nodeId = "G_MO_AntiMagic", moAffinity = "AntiMagic" },
            };

        private static readonly ConditionalWeakTable<PassiveTreeTracker, Pawn> Owners =
            new ConditionalWeakTable<PassiveTreeTracker, Pawn>();

        private static HediffDef martialHediffCache;

        public static HediffDef MartialAwakeningHediff
        {
            get
            {
                if (martialHediffCache == null)
                    martialHediffCache = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_Talent_G_Martial");
                return martialHediffCache;
            }
        }

        /// <summary>清理旧档/热替换前已解锁的独立 G_Martial 节点 ID（节点 Def 已从补丁移除，防原生洗点查节点表报错）。</summary>
        private static System.Reflection.FieldInfo unlockedNodeIdsField;
        private static System.Reflection.FieldInfo unlockedSetField;

        private static void ScrubRemovedMartialNode(PassiveTreeTracker tracker)
        {
            if (tracker == null)
                return;
            try
            {
                if (unlockedNodeIdsField == null)
                    unlockedNodeIdsField = AccessTools.Field(typeof(PassiveTreeTracker), "unlockedNodeIds");
                if (unlockedSetField == null)
                    unlockedSetField = AccessTools.Field(typeof(PassiveTreeTracker), "unlockedSet");
                if (unlockedNodeIdsField?.GetValue(tracker) is List<string> ids
                    && ids.Remove("G_Martial")
                    && unlockedSetField?.GetValue(tracker) is HashSet<string> set)
                {
                    set.Remove("G_Martial");
                }
            }
            catch (Exception)
            {
                // 字段签名变动时忽略，不阻断洗点
            }
        }

        public static bool IsPlayerPoolPawn(Pawn pawn, out CompPawnProgress mmt)
        {
            mmt = pawn != null && pawn.Faction != null && pawn.Faction.IsPlayer
                ? CompPawnProgress.Get(pawn)
                : null;
            return mmt != null;
        }

        public static void RegisterOwner(PassiveTreeTracker tracker, Pawn pawn)
        {
            if (tracker == null || pawn == null)
                return;
            if (!Owners.TryGetValue(tracker, out Pawn cur) || cur != pawn)
            {
                Owners.Remove(tracker);
                Owners.Add(tracker, pawn);
            }
        }

        private static bool TryGetOwnerPool(PassiveTreeTracker tracker, out CompPawnProgress mmt)
        {
            mmt = null;
            return tracker != null && Owners.TryGetValue(tracker, out Pawn pawn)
                && IsPlayerPoolPawn(pawn, out mmt);
        }

        /// <summary>周期/开窗同步：镜像 availablePoints = talentPoints，并补回账本中已解锁的特殊节点。</summary>
        public static void SyncPoolForPawn(Pawn pawn)
        {
            if (!IsPlayerPoolPawn(pawn, out CompPawnProgress mmt))
                return;
            IsekaiComponent ic = pawn.GetComp<IsekaiComponent>();
            PassiveTreeTracker tracker = ic?.passiveTree;
            if (tracker == null)
                return;
            RegisterOwner(tracker, pawn);
            tracker.availablePoints = mmt.talentPoints;
            // 兜底：任何非本桥途径导致已记账特殊节点从树中丢失时，同步回退其 MO/IOK 效果并清出账本
            ReconcileRemovedSpecials(pawn, mmt, tracker);
            tracker.availablePoints = mmt.talentPoints;
            // 历练池兜底结算：所有未经抑制的历练点净增加同步 1:1 发 Isekai 属性点（退款路径均已走抑制并推进基线）
            IsekaiStatPointBridge.SyncFromTalentPool(pawn);
        }

        /// <summary>旧档迁移：旧通用树 unlockedTalents 中的特殊节点转入 constellationUnlocks 账本并直接登记解锁；
        /// 旧被动 hediff 保留在身上不回收（对应 HediffDef 保留在 XML 防红字），不重复扣点。</summary>
        public static void MigrateLegacyTalentTree(CompPawnProgress comp)
        {
            if (comp == null || comp.isekaiConstellationMigrated)
                return;
            comp.isekaiConstellationMigrated = true;
            if (comp.unlockedTalents != null)
            {
                for (int i = 0; i < comp.unlockedTalents.Count; i++)
                {
                    string key = comp.unlockedTalents[i];
                    if (string.IsNullOrEmpty(key))
                        continue;
                    int sep = key.LastIndexOf(':');
                    string nid = sep >= 0 ? key.Substring(sep + 1) : key;
                    if (SpecialNodes.ContainsKey(nid) && !comp.constellationUnlocks.Contains(nid))
                        comp.constellationUnlocks.Add(nid);
                }
                comp.unlockedTalents.Clear();
                comp.InvalidateTalentCache();
            }
            Pawn pawn = comp.Pawn;
            PassiveTreeTracker tracker = pawn?.GetComp<IsekaiComponent>()?.passiveTree;
            if (tracker != null)
            {
                ScrubRemovedMartialNode(tracker);
                RegisterOwner(tracker, pawn);
                for (int i = 0; i < comp.constellationUnlocks.Count; i++)
                {
                    string nid = comp.constellationUnlocks[i];
                    if (nid != null && SpecialNodes.ContainsKey(nid) && !tracker.IsUnlocked(nid))
                        tracker.ForceUnlockNode(nid);
                }
                tracker.availablePoints = comp.talentPoints;
            }
        }

        private static PassiveNodeRecord FindNode(PassiveTreeTracker tracker, string nodeId)
        {
            if (tracker == null || nodeId == null)
                return null;
            return tracker.GetTreeDef()?.GetNode(nodeId) ?? tracker.FindTreeForNode(nodeId)?.GetNode(nodeId);
        }

        /// <summary>解锁 MMT 特殊节点的额外门禁（在原生 CanUnlock 通过后追加）。</summary>
        public static bool CheckSpecialGate(Pawn pawn, ConstellationSpecialNode info)
        {
            if (pawn == null || info == null || string.IsNullOrEmpty(info.moAffinity))
                return false;
            if (!ManaOdysseyBridge.Available)
                return false;
            if (ManaOdysseyBridge.IsAttuned(pawn, info.moAffinity))
                return false;
            return ManaOdysseyBridge.AttunedCount(pawn) < ManaOdysseyBridge.AffinitySlots(pawn);
        }

        private static string SpecialGateFailReason(Pawn pawn, ConstellationSpecialNode info)
        {
            if (!ManaOdysseyBridge.Available)
                return "需要安装 Mana Odyssey";
            if (ManaOdysseyBridge.IsAttuned(pawn, info.moAffinity))
                return "已调和该亲和（含分歧变异）";
            return "亲和槽已满（" + ManaOdysseyBridge.AttunedCount(pawn) + "/" + ManaOdysseyBridge.AffinitySlots(pawn)
                + "），可用初级凭证调谐扩槽（后续扩槽需高级/传奇凭证）";
        }

        internal static bool TryUnlockSpecialPlayer(PassiveTreeTracker tracker, Pawn pawn, CompPawnProgress mmt,
            string nodeId, bool quiet, out bool result)
        {
            result = false;
            ConstellationSpecialNode info = SpecialNodes[nodeId];
            if (tracker.IsUnlocked(nodeId))
                return true;

            tracker.availablePoints = mmt.talentPoints;
            if (!tracker.CanUnlock(nodeId, pawn))
                return true;
            if (!CheckSpecialGate(pawn, info))
            {
                if (!quiet)
                    Messages.Message("无法觉醒「" + nodeId + "」：" + SpecialGateFailReason(pawn, info), MessageTypeDefOf.RejectInput, false);
                return true;
            }

            PassiveNodeRecord node = FindNode(tracker, nodeId);
            if (node == null)
                return true;

            // 先做外部效果，失败则不扣点、不登记节点
            bool wasMage = ManaOdysseyBridge.IsMage(pawn);
            if (!ManaOdysseyBridge.GrantAffinity(pawn, info.moAffinity, out string moFail))
            {
                if (!quiet)
                    Messages.Message("亲和觉醒失败：" + moFail, MessageTypeDefOf.RejectInput, false);
                return true;
            }
            if (!wasMage && ManaOdysseyBridge.IsMage(pawn))
                mmt.mmtGrantedMage = true;

            // MO 亲和解锁同时解锁武术：发放 MMT_Talent_G_Martial hediff（武术页签 + 体力条放行），不另收凭证
            bool grantedMartialNow = false;
            HediffDef mh = MartialAwakeningHediff;
            if (mh != null && pawn.health != null && !pawn.health.hediffSet.HasHediff(mh))
            {
                pawn.health.AddHediff(mh);
                mmt.mmtGrantedMartial = true;
                grantedMartialNow = true;
            }
            else if (mh == null)
            {
                Log.Warning("[myModeTest] MO 亲和已解锁，但缺少 MMT_Talent_G_Martial HediffDef，同步武术觉醒未挂上。");
            }
            // 武术首次解锁默认 1 学派槽（+ 武术独立调谐额外槽），立即同步底层 slots 字段
            if (mh != null && pawn.health != null && pawn.health.hediffSet.HasHediff(mh))
                MartialBridge.SyncSchoolSlots(pawn);

            tracker.availablePoints -= node.cost;
            tracker.ForceUnlockNode(nodeId);
            mmt.talentPoints = Mathf.Max(0, tracker.availablePoints);
            tracker.availablePoints = mmt.talentPoints;
            IsekaiStatPointBridge.SyncFromTalentPool(pawn);
            if (!mmt.constellationUnlocks.Contains(nodeId))
                mmt.constellationUnlocks.Add(nodeId);
            if (!quiet && grantedMartialNow)
            {
                Messages.Message(pawn.LabelShort + " 武术同步觉醒：开启体术修行之路（随亲和觉醒赠送；在 Mana 页签内使用武术页签，升段需体术突破）",
                    pawn, MessageTypeDefOf.PositiveEvent);
            }
            result = true;
            return true;
        }

        private static bool AnyMoSpecialUnlocked(PassiveTreeTracker tracker)
        {
            foreach (KeyValuePair<string, ConstellationSpecialNode> kv in SpecialNodes)
            {
                if (tracker.IsUnlocked(kv.Key))
                    return true;
            }
            return false;
        }

        /// <summary>对照 constellationUnlocks 账本，找出已从 Isekai 树解锁列表中消失的特殊节点并回退其 MO/IOK 效果。
        /// 原生 Respec/FullRespec 的节点 cost 已退进 availablePoints；本方法内的 IOK 学派 Respec 经 Award 把返还洞察
        /// 直接加进 mmt.talentPoints，调用方需把这段差值合并进统一池后再镜像。</summary>
        public static void ReconcileRemovedSpecials(Pawn pawn, CompPawnProgress mmt, PassiveTreeTracker tracker)
        {
            if (pawn == null || mmt?.constellationUnlocks == null || tracker == null)
                return;
            if (!mmt.martialLegacyScrubbed)
            {
                ScrubRemovedMartialNode(tracker);
                mmt.martialLegacyScrubbed = true;
            }
            for (int i = mmt.constellationUnlocks.Count - 1; i >= 0; i--)
            {
                string nid = mmt.constellationUnlocks[i];
                if (nid == null || !SpecialNodes.TryGetValue(nid, out ConstellationSpecialNode info))
                {
                    mmt.constellationUnlocks.RemoveAt(i);
                    continue;
                }
                if (tracker.IsUnlocked(nid))
                    continue;

                ManaOdysseyBridge.RevokeNodeAffinity(pawn, info.moAffinity);
                mmt.constellationUnlocks.RemoveAt(i);
            }

            if (mmt.mmtGrantedMage && !AnyMoSpecialUnlocked(tracker)
                && ManaOdysseyBridge.DemoteMageIfNoAttuned(pawn))
            {
                mmt.mmtGrantedMage = false;
            }

            if (mmt.mmtGrantedMartial && !AnyMoSpecialUnlocked(tracker))
            {
                MartialBridge.RevokeMartialAwakening(pawn);
                mmt.mmtGrantedMartial = false;
            }
        }

        [ThreadStatic] private static CompPawnProgress s_opPool;
        [ThreadStatic] private static int s_savedTalentPoints;
        [ThreadStatic] private static bool s_keepPoolOnWipe;

        /// <summary>Respec/FullRespec 前把统一池物化进 availablePoints；ResetToFresh 前仅记录池值防止原生清零。
        /// 全程挂属性点发放抑制：洗点退回的历练点不再重复发属性点。</summary>
        internal static void BeginRespecOrResetOp(PassiveTreeTracker tracker, bool keepPoolOnWipe)
        {
            IsekaiStatPointBridge.PushSuppress();
            ScrubRemovedMartialNode(tracker);
            s_opPool = TryGetOwnerPool(tracker, out CompPawnProgress mmt) ? mmt : null;
            s_keepPoolOnWipe = keepPoolOnWipe;
            s_savedTalentPoints = 0;
            if (s_opPool != null)
            {
                s_savedTalentPoints = s_opPool.talentPoints;
                if (!keepPoolOnWipe)
                    tracker.availablePoints = s_opPool.talentPoints;
            }
        }

        internal static void EndRespecOrResetOp(PassiveTreeTracker tracker)
        {
            CompPawnProgress mmt = s_opPool;
            try
            {
                bool keepPool = s_keepPoolOnWipe;
                int savedPoints = s_savedTalentPoints;
                s_opPool = null;
                s_keepPoolOnWipe = false;
                s_savedTalentPoints = 0;
                if (mmt == null)
                    return;

                if (keepPool)
                {
                    // ResetToFresh 原生把 availablePoints 清 0 且不退节点费；统一历练池不被清零
                    tracker.availablePoints = savedPoints;
                    mmt.talentPoints = savedPoints;
                }

                int tpBefore = mmt.talentPoints;
                ReconcileRemovedSpecials(mmt.Pawn, mmt, tracker);
                int tpDelta = mmt.talentPoints - tpBefore;
                int merged = Mathf.Max(0, tracker.availablePoints + tpDelta);
                mmt.talentPoints = merged;
                tracker.availablePoints = merged;
            }
            finally
            {
                // 先在仍抑制状态下把洗点退款吸收进基线，再解除抑制（防止抑制解除后被周期兜底补发属性点）
                try
                {
                    IsekaiStatPointBridge.SyncFromTalentPool(mmt?.Pawn);
                }
                finally
                {
                    IsekaiStatPointBridge.PopSuppress();
                }
            }
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.CanUnlock), new Type[] { typeof(string), typeof(Pawn) })]
    public static class Patch_Constellation_CanUnlock
    {
        public static void Prefix(PassiveTreeTracker __instance, Pawn pawn)
        {
            if (IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out CompPawnProgress mmt))
                __instance.availablePoints = mmt.talentPoints;
        }

        public static void Postfix(PassiveTreeTracker __instance, string nodeId, Pawn pawn, ref bool __result)
        {
            if (!__result || nodeId == null || !IsekaiConstellationBridge.SpecialNodes.TryGetValue(nodeId, out ConstellationSpecialNode info))
                return;
            if (!IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out _))
            {
                __result = false;
                return;
            }
            if (!IsekaiConstellationBridge.CheckSpecialGate(pawn, info))
                __result = false;
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.Unlock), new Type[] { typeof(string), typeof(Pawn), typeof(bool) })]
    public static class Patch_Constellation_Unlock
    {
        public static bool Prefix(PassiveTreeTracker __instance, string nodeId, Pawn pawn, bool quiet, ref bool __result)
        {
            if (!IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out CompPawnProgress mmt))
                return true;
            __instance.availablePoints = mmt.talentPoints;
            if (!IsekaiConstellationBridge.SpecialNodes.ContainsKey(nodeId))
                return true;

            // 特殊节点在 Prefix 内完整自处理（内部调用 CanUnlock 走上面的 CanUnlock 补丁）
            IsekaiConstellationBridge.TryUnlockSpecialPlayer(__instance, pawn, mmt, nodeId, quiet, out __result);
            return false;
        }

        public static void Postfix(PassiveTreeTracker __instance, Pawn pawn)
        {
            if (IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out CompPawnProgress mmt))
            {
                mmt.talentPoints = Mathf.Max(0, __instance.availablePoints);
                __instance.availablePoints = mmt.talentPoints;
                IsekaiStatPointBridge.SyncFromTalentPool(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.TryUnlockChain))]
    public static class Patch_Constellation_TryUnlockChain
    {
        public static void Prefix(PassiveTreeTracker __instance, Pawn pawn)
        {
            if (IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out CompPawnProgress mmt))
                __instance.availablePoints = mmt.talentPoints;
        }

        public static void Postfix(PassiveTreeTracker __instance, Pawn pawn)
        {
            if (IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out CompPawnProgress mmt))
            {
                mmt.talentPoints = Mathf.Max(0, __instance.availablePoints);
                __instance.availablePoints = mmt.talentPoints;
                IsekaiStatPointBridge.SyncFromTalentPool(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.OnLevelUp), new Type[] { typeof(int), typeof(Pawn) })]
    public static class Patch_Constellation_OnLevelUp
    {
        public static bool Prefix(PassiveTreeTracker __instance, Pawn pawn)
        {
            // 玩家殖民者的天赋点由 CompPawnProgress.AddXp 按每级 1 点发放，不再发原生每 5 级 1 星点
            return !IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out _);
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.RetroactiveGrant), new Type[] { typeof(int), typeof(Pawn) })]
    public static class Patch_Constellation_RetroactiveGrant
    {
        public static bool Prefix(PassiveTreeTracker __instance, Pawn pawn)
        {
            return !IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out _);
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.Respec), new Type[0])]
    public static class Patch_Constellation_Respec
    {
        public static void Prefix(PassiveTreeTracker __instance)
        {
            IsekaiConstellationBridge.BeginRespecOrResetOp(__instance, false);
        }

        public static void Postfix(PassiveTreeTracker __instance)
        {
            IsekaiConstellationBridge.EndRespecOrResetOp(__instance);
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.FullRespec), new Type[0])]
    public static class Patch_Constellation_FullRespec
    {
        public static void Prefix(PassiveTreeTracker __instance)
        {
            IsekaiConstellationBridge.BeginRespecOrResetOp(__instance, false);
        }

        public static void Postfix(PassiveTreeTracker __instance)
        {
            IsekaiConstellationBridge.EndRespecOrResetOp(__instance);
        }
    }

    [HarmonyPatch(typeof(PassiveTreeTracker), nameof(PassiveTreeTracker.ResetToFresh), new Type[0])]
    public static class Patch_Constellation_ResetToFresh
    {
        public static void Prefix(PassiveTreeTracker __instance)
        {
            IsekaiConstellationBridge.BeginRespecOrResetOp(__instance, true);
        }

        public static void Postfix(PassiveTreeTracker __instance)
        {
            IsekaiConstellationBridge.EndRespecOrResetOp(__instance);
        }
    }

    [HarmonyPatch(typeof(CompUseEffect_StarFragment), nameof(CompUseEffect_StarFragment.DoEffect))]
    public static class Patch_Constellation_StarFragmentUse
    {
        public static void Prefix(Pawn usedBy)
        {
            if (IsekaiConstellationBridge.IsPlayerPoolPawn(usedBy, out CompPawnProgress mmt))
            {
                PassiveTreeTracker tracker = usedBy.GetComp<IsekaiComponent>()?.passiveTree;
                if (tracker != null)
                    tracker.availablePoints = mmt.talentPoints;
            }
        }

        public static void Postfix(Pawn usedBy)
        {
            if (IsekaiConstellationBridge.IsPlayerPoolPawn(usedBy, out CompPawnProgress mmt))
            {
                PassiveTreeTracker tracker = usedBy?.GetComp<IsekaiComponent>()?.passiveTree;
                if (tracker != null)
                {
                    // 星碎片吸收赠送的 starPoints（默认 +1）并入统一历练池，兼职次数由原生累加；属历练点净收入，同步发属性点
                    mmt.talentPoints = Mathf.Max(0, tracker.availablePoints);
                    tracker.availablePoints = mmt.talentPoints;
                    IsekaiStatPointBridge.SyncFromTalentPool(usedBy);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Window_SkillTree), MethodType.Constructor, new Type[] { typeof(Pawn) })]
    public static class Patch_Constellation_SkillTreeCtor
    {
        public static void Postfix(Pawn pawn)
        {
            IsekaiComponent ic = pawn?.GetComp<IsekaiComponent>();
            if (ic?.passiveTree != null)
                IsekaiConstellationBridge.RegisterOwner(ic.passiveTree, pawn);
        }
    }

    [HarmonyPatch(typeof(Window_SkillTree), nameof(Window_SkillTree.DoWindowContents))]
    public static class Patch_Constellation_SkillTreeContents
    {
        private static Pawn lastPawn;
        private static int lastTick = -1000;

        public static void Prefix(Pawn ___pawn)
        {
            // DoWindowContents 每个 OnGUI 事件调用多次；重对账 10 tick 一次足够，点数镜像在 AddXp 等处已即时同步
            int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (ReferenceEquals(lastPawn, ___pawn) && now >= lastTick && now - lastTick < 10)
                return;
            lastPawn = ___pawn;
            lastTick = now;
            IsekaiConstellationBridge.SyncPoolForPawn(___pawn);
        }
    }
}
