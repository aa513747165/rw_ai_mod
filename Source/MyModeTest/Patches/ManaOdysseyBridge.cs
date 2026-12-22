using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // Mana Odyssey 软兼容反射桥（mmt-mo-magic-panel-design.md §二）：
    // MMT 对 MO 零编译期依赖，全部经 GenTypes + AccessTools 缓存成员，MO 未安装时 Available=false、
    // 所有 API 失败安全静默返回。UI 能力（两个 MO 窗口）独立降级为 UIAvailable。
    // 任何调用都不向 MMT 侧泄漏 MO 的 Type（亲和元数据走 AffinityMeta DTO）。

    /// <summary>MO 亲和元数据（key/显示名/类别/颜色/父亲和；分歧亲和 parent 非空）。</summary>
    public struct AffinityMeta
    {
        public string key;
        public string label;
        public string kind;
        public Color color;
        public string parent;
    }

    public static class ManaOdysseyBridge
    {
        /// <summary>核心成员探测成功（comp/Awaken/Attune/Steal/DevAddSlot/attuneKind 字段等）。</summary>
        public static bool Available { get; private set; }
        /// <summary>Window_Grimoire.Open / Window_MagicTree.Open 探测成功（独立降级）。</summary>
        public static bool UIAvailable { get; private set; }

        /// <summary>职业凭证调谐的额外亲和槽上限（与 comp XML maxExtraSlots 双保险）。</summary>
        public const int MaxExtraSlots = 3;

        private static bool inited;

        private static Type coreType;
        private static MethodInfo isMageGetter;
        private static MethodInfo awakenMethod;
        private static MethodInfo canAttuneMethod;
        private static MethodInfo attuneMethod;
        private static MethodInfo stealMethod;
        private static MethodInfo kindGetter;
        private static MethodInfo isAttunedMethod;
        private static MethodInfo affinitySlotsGetter;
        private static MethodInfo attunedCountGetter;
        private static MethodInfo attunedAffinitiesGetter;
        private static MethodInfo stageGetter;
        private static MethodInfo spellPointsGetter;
        private static MethodInfo syncTraitsMethod;
        private static MethodInfo meditatingGetter;
        private static MethodInfo devAddSlotMethod;
        private static FieldInfo attuneKindField;
        private static FieldInfo extraSlotsField;
        private static FieldInfo spellPointsField;
        private static FieldInfo mageField;
        // 洗点回退用字段（可选探测：缺失只停用回退，不影响 MO 其它桥功能）
        private static FieldInfo attunedField;
        private static FieldInfo affinityField;
        private static FieldInfo castableField;
        private static FieldInfo battleField;
        private static FieldInfo bonusesField;

        private static Type affinitiesType;
        private static PropertyInfo affinitiesAllProp;
        private static MethodInfo affinitiesLabelMethod;

        private static MethodInfo grimoireOpenMethod;
        private static MethodInfo magicTreeOpenMethod;

        // —— 升阶门禁（2026-12-02 需求：殖民者升阶需突破物品，MO 不再自动升阶）——

        /// <summary>升阶门禁成员探测成功（refined/lent/stageSeen 字段、CoreStage 工具、Reached 方法）。</summary>
        public static bool StageGateAvailable { get; private set; }

        private static FieldInfo refinedField;
        private static FieldInfo lentField;
        private static FieldInfo stageSeenField;
        private static MethodInfo reachedMethod;
        private static MethodInfo coreStageAtMethod;
        private static MethodInfo coreStageHoursToMethod;
        private static MethodInfo coreStageHoursForMethod;
        private static MethodInfo magicStatChangedMethod;
        private static int coreStageCount;

        /// <summary>MyModeTestMod 构造函数 PatchAll 后调用；失败只记日志，不影响 MMT 其他功能。</summary>
        public static void TryInit()
        {
            if (inited)
            {
                return;
            }
            inited = true;
            coreType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Core.CompManaCore");
            if (coreType == null)
            {
                // 未安装 Mana Odyssey，静默跳过
                return;
            }
            try
            {
                isMageGetter = AccessTools.PropertyGetter(coreType, "IsMage");
                awakenMethod = AccessTools.Method(coreType, "Awaken", new[] { typeof(bool) });
                canAttuneMethod = AccessTools.Method(coreType, "CanAttune", new[] { typeof(string) });
                attuneMethod = AccessTools.Method(coreType, "Attune", new[] { typeof(string) });
                stealMethod = AccessTools.Method(coreType, "Steal", new[] { typeof(string) });
                kindGetter = AccessTools.PropertyGetter(coreType, "Kind");
                isAttunedMethod = AccessTools.Method(coreType, "IsAttuned", new[] { typeof(string) });
                affinitySlotsGetter = AccessTools.PropertyGetter(coreType, "AffinitySlots");
                attunedCountGetter = AccessTools.PropertyGetter(coreType, "AttunedCount");
                attunedAffinitiesGetter = AccessTools.PropertyGetter(coreType, "AttunedAffinities");
                stageGetter = AccessTools.PropertyGetter(coreType, "Stage");
                spellPointsGetter = AccessTools.PropertyGetter(coreType, "SpellPoints");
                syncTraitsMethod = AccessTools.Method(coreType, "SyncTraits");
                meditatingGetter = AccessTools.PropertyGetter(coreType, "Meditating");
                devAddSlotMethod = AccessTools.Method(coreType, "DevAddSlot");
                attuneKindField = AccessTools.Field(coreType, "attuneKind");
                extraSlotsField = AccessTools.Field(coreType, "extraSlots");
                spellPointsField = AccessTools.Field(coreType, "spellPoints");
                mageField = AccessTools.Field(coreType, "mage");
                attunedField = AccessTools.Field(coreType, "attuned");
                affinityField = AccessTools.Field(coreType, "affinity");
                castableField = AccessTools.Field(coreType, "castable");
                battleField = AccessTools.Field(coreType, "battle");
                bonusesField = AccessTools.Field(coreType, "bonuses");
                affinitiesType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Core.Affinities");
                affinitiesAllProp = AccessTools.Property(affinitiesType, "All");
                affinitiesLabelMethod = AccessTools.Method(affinitiesType, "Label", new[] { typeof(string) });

                bool coreOk = isMageGetter != null && awakenMethod != null && canAttuneMethod != null
                    && attuneMethod != null && stealMethod != null && kindGetter != null
                    && isAttunedMethod != null && affinitySlotsGetter != null && attunedCountGetter != null
                    && attunedAffinitiesGetter != null && stageGetter != null && spellPointsGetter != null
                    && syncTraitsMethod != null && meditatingGetter != null && devAddSlotMethod != null
                    && attuneKindField != null && extraSlotsField != null && spellPointsField != null
                    && mageField != null
                    && affinitiesType != null && affinitiesAllProp != null && affinitiesLabelMethod != null;
                if (!coreOk)
                {
                    Log.Warning("[myModeTest] Mana Odyssey 桥：核心成员探测不完整（MO 版本变动？），MO 联动功能停用。");
                    return;
                }
                Available = true;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] Mana Odyssey 桥初始化失败：" + e);
                return;
            }
            try
            {
                Type grimoire = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Hud.Window_Grimoire");
                Type magicTree = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Hud.Window_MagicTree");
                grimoireOpenMethod = AccessTools.Method(grimoire, "Open", new[] { typeof(Pawn), typeof(string) });
                magicTreeOpenMethod = AccessTools.Method(magicTree, "Open", new[] { typeof(Pawn), typeof(string) });
                UIAvailable = grimoireOpenMethod != null && magicTreeOpenMethod != null;
                if (!UIAvailable)
                {
                    Log.Warning("[myModeTest] Mana Odyssey 桥：MO 窗口未找到，MO 图鉴/亲和树直达入口不可用（不影响亲和觉醒节点）。");
                }
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] Mana Odyssey 桥：窗口探测失败：" + e);
            }
            if (Available)
            {
                TryInitStageGate();
                Log.Message("[myModeTest] Mana Odyssey 桥已连接（UI " + (UIAvailable ? "可用" : "降级")
                    + "，升阶门禁 " + (StageGateAvailable ? "可用" : "停用") + "）。");
            }
        }

        /// <summary>升阶门禁成员探测（独立降级：缺失只停用升阶门禁/突破功能，不影响桥其他能力）。</summary>
        private static void TryInitStageGate()
        {
            try
            {
                refinedField = AccessTools.Field(coreType, "refined");
                lentField = AccessTools.Field(coreType, "lent");
                stageSeenField = AccessTools.Field(coreType, "stageSeen");
                reachedMethod = AccessTools.Method(coreType, "Reached");
                Type coreStageType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Core.CoreStage");
                coreStageAtMethod = AccessTools.Method(coreStageType, "At");
                coreStageHoursToMethod = AccessTools.Method(coreStageType, "HoursTo");
                coreStageHoursForMethod = AccessTools.Method(coreStageType, "HoursFor");
                FieldInfo countField = AccessTools.Field(coreStageType, "Count");
                coreStageCount = countField != null && countField.GetValue(null) is int n ? n : 0;
                // 蓝量/回复 stat 刷新（MO 内部 PushStages 用）；缺失仅 stat 延迟刷新，不阻塞门禁
                magicStatChangedMethod = AccessTools.Method(
                    GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Core.MagicStatDefOf"), "Changed");
                if (refinedField == null || lentField == null || stageSeenField == null || reachedMethod == null
                    || coreStageAtMethod == null || coreStageHoursToMethod == null || coreStageHoursForMethod == null
                    || coreStageCount <= 0)
                {
                    Log.Warning("[myModeTest] Mana Odyssey 桥：升阶门禁成员探测不完整（MO 版本变动？），升阶门禁停用。");
                    return;
                }
                StageGateAvailable = true;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] Mana Odyssey 桥：升阶门禁探测失败：" + e.Message);
            }
        }

        // —— 内部成员访问（桥外不接触 MO 类型） ——

        internal static Type CoreType => coreType;
        internal static FieldInfo SpellPointsField => spellPointsField;
        internal static MethodInfo SpellPointsGetter => spellPointsGetter;

        private static T Get<T>(object obj, MethodInfo getter, T fallback)
        {
            if (obj == null || getter == null)
            {
                return fallback;
            }
            try
            {
                object v = getter.Invoke(obj, null);
                return v is T t ? t : fallback;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        /// <summary>读 MO 魔核 Kind（AttuneKind 枚举装箱后 is int 恒 false，不能走 Get&lt;int&gt;，需 Convert）。失败返回 -1。</summary>
        private static int KindRaw(object core)
        {
            try
            {
                object v = kindGetter?.Invoke(core, null);
                return v != null ? Convert.ToInt32(v) : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        /// <summary>诊断用：反射读 MO comp 任意字段的字符串值（失败返回 "?err"）。</summary>
        private static string FieldRaw(object core, string name)
        {
            try
            {
                object v = AccessTools.Field(core.GetType(), name)?.GetValue(core);
                return v == null ? "null" : v.ToString();
            }
            catch (Exception e)
            {
                return "?err:" + e.GetType().Name;
            }
        }

        // —— comp 读取（pawn 维） ——

        /// <summary>取小人的 MO 魔核 comp（object 包装，桥外不触 MO 类型）。</summary>
        public static bool TryGetCore(Pawn pawn, out object core)
        {
            core = null;
            if (!Available || pawn?.AllComps == null)
            {
                return false;
            }
            List<ThingComp> comps = pawn.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                if (coreType.IsInstanceOfType(comps[i]))
                {
                    core = comps[i];
                    return true;
                }
            }
            return false;
        }

        public static bool IsMage(Pawn pawn)
        {
            return TryGetCore(pawn, out object core) && Get(core, isMageGetter, false);
        }

        public static int AffinitySlots(Pawn pawn)
        {
            return TryGetCore(pawn, out object core) ? Get(core, affinitySlotsGetter, 0) : 0;
        }

        public static int AttunedCount(Pawn pawn)
        {
            return TryGetCore(pawn, out object core) ? Get(core, attunedCountGetter, 0) : 0;
        }

        public static bool IsAttuned(Pawn pawn, string key)
        {
            if (!TryGetCore(pawn, out object core) || key == null)
            {
                return false;
            }
            try
            {
                return isAttunedMethod.Invoke(core, new object[] { key }) is bool b && b;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>额外亲和槽（MO 序列化字段 moExtraSlots，读档安全）。</summary>
        public static int ExtraSlots(Pawn pawn)
        {
            if (!TryGetCore(pawn, out object core))
            {
                return 0;
            }
            try
            {
                return extraSlotsField.GetValue(core) is int n ? n : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>MO 可用亲和槽（玩家殖民者口径）：默认 0 槽（觉醒法师也不送基础槽），只算「调谐亲和槽」凭证累计的 extraSlots
        /// （上限 MaxExtraSlots=3），与武术学派槽的觉醒默认 1 槽 + martialExtraSlots 完全分开。非玩家返回 -1 由调用方放行原生。</summary>
        public static int MoSlots(Pawn pawn)
        {
            if (pawn?.Faction == null || !pawn.Faction.IsPlayer)
                return -1;
            return Mathf.Clamp(ExtraSlots(pawn), 0, MaxExtraSlots);
        }

        public static int Stage(Pawn pawn)
        {
            return TryGetCore(pawn, out object core) ? Get(core, stageGetter, 0) : 0;
        }

        public static bool Meditating(Pawn pawn)
        {
            return TryGetCore(pawn, out object core) && Get(core, meditatingGetter, false);
        }

        public static List<string> AttunedAffinities(Pawn pawn)
        {
            List<string> result = new List<string>();
            if (!TryGetCore(pawn, out object core))
            {
                return result;
            }
            try
            {
                if (attunedAffinitiesGetter.Invoke(core, null) is IEnumerable e)
                {
                    foreach (object k in e)
                    {
                        if (k is string s)
                        {
                            result.Add(s);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // 反射异常按空列表返回
            }
            return result;
        }

        // —— 亲和元数据 ——

        /// <summary>全部亲和（含分歧亲和，parent 非空）。MO 缺席返回空列表。</summary>
        public static IReadOnlyList<AffinityMeta> AllAffinities()
        {
            if (!Available)
            {
                return new List<AffinityMeta>();
            }
            if (cachedAffinities != null)
            {
                return cachedAffinities;
            }
            List<AffinityMeta> list = new List<AffinityMeta>();
            try
            {
                if (affinitiesAllProp.GetValue(null) is Array arr)
                {
                    Type infoType = affinitiesType.GetNestedType("Info");
                    FieldInfo keyF = AccessTools.Field(infoType, "key");
                    FieldInfo kindF = AccessTools.Field(infoType, "kind");
                    FieldInfo colorF = AccessTools.Field(infoType, "color");
                    FieldInfo parentF = AccessTools.Field(infoType, "parent");
                    foreach (object info in arr)
                    {
                        string key = keyF?.GetValue(info) as string;
                        if (key == null)
                        {
                            continue;
                        }
                        list.Add(new AffinityMeta
                        {
                            key = key,
                            label = LabelOf(key),
                            kind = kindF?.GetValue(info)?.ToString() ?? "",
                            color = colorF?.GetValue(info) is Color c ? c : Color.white,
                            parent = parentF?.GetValue(info) as string,
                        });
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] Mana Odyssey 桥：亲和元数据读取失败：" + e.Message);
            }
            cachedAffinities = list;
            return cachedAffinities;
        }

        private static IReadOnlyList<AffinityMeta> cachedAffinities;

        private static string LabelOf(string key)
        {
            try
            {
                return affinitiesLabelMethod.Invoke(null, new object[] { key }) as string ?? key;
            }
            catch (Exception)
            {
                return key;
            }
        }

        /// <summary>某基础亲和的分歧变异亲和 key 列表（parent==baseKey）。</summary>
        public static List<string> DivergentsOf(string baseKey)
        {
            List<string> result = new List<string>();
            if (baseKey == null)
            {
                return result;
            }
            foreach (AffinityMeta meta in AllAffinities())
            {
                if (meta.parent == baseKey)
                {
                    result.Add(meta.key);
                }
            }
            return result;
        }

        // —— 行为 API ——

        /// <summary>
        /// 定向解锁亲和（天赋树亲和觉醒节点的核心路径，mmt-mo-magic-panel-design.md §二）：
        /// 非法师先 Awaken（raw-mana 觉醒）→ 强制 Kind=Single（Unattuned 0 槽兜底）
        /// → 本体+分歧变异等概率随机一个 → CanAttune/Attune 占槽（分歧亲和同在 Affinities.All，可走 Attune）。
        /// 全程只动 MO 自身序列化字段，读档安全。
        /// </summary>
        public static bool GrantAffinity(Pawn pawn, string affinityKey, out string failReason)
        {
            failReason = null;
            if (!Available || !TryGetCore(pawn, out object core))
            {
                failReason = "MO 数据缺失";
                return false;
            }
            // 亲和 key 有效性（含基础 17 与分歧；调和只许基础亲和）
            bool valid = false;
            foreach (AffinityMeta meta in AllAffinities())
            {
                if (meta.key == affinityKey)
                {
                    valid = true;
                    break;
                }
            }
            if (!valid)
            {
                failReason = "未知亲和：" + affinityKey;
                return false;
            }
            try
            {
                // 非法师 → raw-mana 觉醒（mage=true, affinity=null；MO 内部含 SyncTraits）
                bool firstAwakened = !Get(core, isMageGetter, false);
                if (firstAwakened)
                {
                    awakenMethod.Invoke(core, new object[] { true });
                    if (!Get(core, isMageGetter, false))
                    {
                        // 兜底：Awaken 后 mage 仍被抹掉（外部补丁/特质回退）时，traitMemo 已由第一次
                        // SyncTraits 初始化，直接写字段 mage=true 再同步：签名一致不再回退，并补挂 MO 起源特质。
                        // （2026-12-01 Smiley 案例真根因：MMT 自家 ManaColonistRng.RollPostfix 无条件洗白
                        // mage——Roll() 被 IsMage/SyncTraits 每次空调用都触发 postfix，已加 rolled 守卫修复。）
                        mageField.SetValue(core, true);
                        syncTraitsMethod.Invoke(core, null);
                    }
                }
                if (!Get(core, isMageGetter, false))
                {
                    failReason = "MO 觉醒未生效（仍是非法师）";
                    Log.Warning("[myModeTest] 亲和觉醒诊断：" + pawn.LabelShort + " Awaken+强制 mage 后 isMage 仍 false"
                        + " compType=" + core.GetType().FullName
                        + " mageField=" + FieldRaw(core, "mage")
                        + " rolled=" + FieldRaw(core, "rolled")
                        + " traitMemo=" + FieldRaw(core, "traitMemo"));
                    return false;
                }
                // 强制 Kind=Single：先触发 Kind getter（懒 roll 写 attuneKind 字段）。
                // 初次觉醒无论 roll 成什么都改写为 Single(1)——MO 懒 roll 有 ~3% 概率给 Dual/Tri/Quadra
                // （2/3/4 槽），不拦觉醒会白送额外亲和槽（2026-12-02 用户报告「觉醒多给一槽」）；
                // MMT 扩槽只走凭证调谐。已是法师的后续觉醒保留既有 Kind（旧档已升上来的不动），
                // 仅兜 Unattuned(0) 改写（0 槽无法 Attune）。（枚举装箱不能走 Get<int>，必须 KindRaw/Convert）
                int kind = KindRaw(core);
                if (firstAwakened ? kind != 1 : kind == 0)
                {
                    attuneKindField.SetValue(core, 1);
                    syncTraitsMethod.Invoke(core, null);
                }
                // 随机觉醒其一：本体 + 全部分歧变异等概率取一（2026-12-01 用户确认「正常是这四个随机一个」，
                // 不再本体+分歧双解锁）。分歧亲和同在 Affinities.All，统一走 Attune 占槽、计入 AttunedCount
                List<string> candidates = new List<string> { affinityKey };
                candidates.AddRange(DivergentsOf(affinityKey));
                string picked = candidates.TryRandomElement(out string p) ? p : affinityKey;
                // 槽位与重复检查（复用 MO 原生门禁，失败原因翻成中文）
                if (IsAttuned(pawn, picked))
                {
                    failReason = "已调和该亲和";
                    return false;
                }
                if (AttunedCount(pawn) >= AffinitySlots(pawn))
                {
                    failReason = "亲和槽已满（" + AttunedCount(pawn) + "/" + AffinitySlots(pawn) + "），需先用凭证举行「调谐亲和槽」仪式开槽";
                    return false;
                }
                if (!(canAttuneMethod.Invoke(core, new object[] { picked }) is bool can && can)
                    || !(attuneMethod.Invoke(core, new object[] { picked }) is bool ok && ok))
                {
                    // 诊断：拆开 MO CanAttune 的子条件（key/法师/已调和/槽位/kind），日志里留真正原因
                    Log.Warning("[myModeTest] 调和被拒诊断：" + pawn.LabelShort + " key=" + picked
                        + " isMage=" + Get(core, isMageGetter, false)
                        + " isAttuned=" + IsAttuned(pawn, picked)
                        + " slots=" + AttunedCount(pawn) + "/" + AffinitySlots(pawn)
                        + " extra=" + ExtraSlots(pawn) + " kind=" + KindRaw(core)
                        + " compId=" + core.GetHashCode());
                    failReason = "MO 拒绝了调和（" + picked + "）";
                    return false;
                }
                // 钉回 Single(1)：防 SyncTraits/Attune 之后底层 attuneKind 留成 Dual(2) 被内联公式读成 2 槽
                if (attuneKindField != null)
                    attuneKindField.SetValue(core, 1);
                // 命中分歧变异时消息点明所属本体
                Messages.Message(picked == affinityKey
                        ? pawn.LabelShort + " 亲和觉醒：「" + LabelOf(picked) + "」"
                        : pawn.LabelShort + " 亲和觉醒：「" + LabelOf(picked) + "」（" + LabelOf(affinityKey) + " 系分歧变异）",
                    pawn, MessageTypeDefOf.PositiveEvent);
                return true;
            }
            catch (Exception e)
            {
                failReason = "反射调用失败：" + e.Message;
                Log.Warning("[myModeTest] GrantAffinity 失败：" + e);
                return false;
            }
        }

        private static void InvalidateCoreCaches(object core)
        {
            castableField?.SetValue(core, null);
            battleField?.SetValue(core, null);
            bonusesField?.SetValue(core, null);
        }

        /// <summary>洗点回退（星座桥专用）：从 attuned 列表移除指定 MO 基础亲和及其全部分歧变异
        /// （与 GrantAffinity 的抽取池 {baseKey}∪DivergentsOf(baseKey) 完全一致；不同 MMT 节点对应不同基础亲和，
        /// 集合互不重叠，不会误删其它节点或原生字段 affinity 授予的调和）。不动 extraSlots（凭证扩槽）与已学法术表。</summary>
        public static int RevokeNodeAffinity(Pawn pawn, string baseKey)
        {
            if (!Available || attunedField == null || pawn == null || string.IsNullOrEmpty(baseKey))
                return 0;
            if (!TryGetCore(pawn, out object core))
                return 0;
            try
            {
                if (!(attunedField.GetValue(core) is List<string> attuned) || attuned.Count == 0)
                    return 0;
                HashSet<string> keys = new HashSet<string> { baseKey };
                foreach (string div in DivergentsOf(baseKey))
                {
                    if (!string.IsNullOrEmpty(div))
                        keys.Add(div);
                }
                int removed = attuned.RemoveAll(k => k != null && keys.Contains(k));
                if (removed > 0)
                {
                    InvalidateCoreCaches(core);
                    syncTraitsMethod?.Invoke(core, null);
                    InvalidateCoreCaches(core);
                }
                return removed;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] MO 洗点回退亲和失败：" + e);
                return 0;
            }
        }

        /// <summary>洗点回退法师身份：仅当当前仍是法师、attuned 列表与原生 affinity 字段均已无任何调和时才降级
        /// 为非法师（清 MO 起源与亲和槽特质，由 MMT 节点下次重新觉醒）；原生法师或仍有其它亲和的法师不动。</summary>
        public static bool DemoteMageIfNoAttuned(Pawn pawn)
        {
            if (!Available || mageField == null || attunedField == null || affinityField == null || pawn == null)
                return false;
            if (!TryGetCore(pawn, out object core))
                return false;
            try
            {
                if (!IsMage(pawn))
                    return false;
                List<string> attuned = attunedField.GetValue(core) as List<string>;
                string originAffinity = affinityField.GetValue(core) as string;
                if ((attuned != null && attuned.Count > 0) || originAffinity != null)
                    return false;

                // SyncTraits 在 traitMemo 漂移时会先从特质反推 mage 字段，故先写 false 跑一遍、再写 false 跑第二遍确保特质清理落稳
                mageField.SetValue(core, false);
                syncTraitsMethod?.Invoke(core, null);
                mageField.SetValue(core, false);
                syncTraitsMethod?.Invoke(core, null);
                InvalidateCoreCaches(core);
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] MO 洗点回退法师身份失败：" + e);
                return false;
            }
        }

        /// <summary>职业凭证调谐 +1 亲和槽（extraSlots 上限双保险）。</summary>
        public static bool AddSlot(Pawn pawn, out string failReason)
        {
            failReason = null;
            if (!Available || !TryGetCore(pawn, out object core))
            {
                failReason = "MO 数据缺失";
                return false;
            }
            if (ExtraSlots(pawn) >= MaxExtraSlots)
            {
                failReason = "亲和槽调谐已达上限（+" + MaxExtraSlots + "）";
                return false;
            }
            try
            {
                int before = AffinitySlots(pawn);
                devAddSlotMethod.Invoke(core, null);
                Messages.Message("亲和槽调谐完成（槽位 " + before + "→" + AffinitySlots(pawn) + "）",
                    pawn, MessageTypeDefOf.PositiveEvent);
                return true;
            }
            catch (Exception e)
            {
                failReason = "反射调用失败：" + e.Message;
                return false;
            }
        }

        // —— 升阶门禁（2026-12-02 需求：殖民者升阶不再自动，经验满后需消耗亲和调谐凭证突破） ——

        /// <summary>MO 魔核总阶位数（探测失败为 0）。</summary>
        public static int StageCount => coreStageCount;

        private static float FieldFloat(FieldInfo f, object core)
        {
            try
            {
                object v = f.GetValue(core);
                return v is float fv ? fv : Convert.ToSingle(v);
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        /// <summary>CoreStage.At(hours, out through) 反射调用：按累计精炼小时数求阶位。
        /// 阶位是方法返回值（hours 按值传递，args[0] 调用后不变；through 才是 out 写回 args[1]）——
        /// 2026-12-02 前误读 args[0]，阶位变成 round(小时数)，经验充满/突破/门禁钳制全部拿错阶位。</summary>
        private static int StageAtRaw(float refinedNow)
        {
            object[] args = { refinedNow, 0f };
            object ret = coreStageAtMethod.Invoke(null, args);
            return ret is int s ? s : Convert.ToInt32(ret);
        }

        private static float HoursTo(int stage)
        {
            object v = coreStageHoursToMethod.Invoke(null, new object[] { stage });
            return v is float f ? f : Convert.ToSingle(v);
        }

        private static float HoursFor(int stage)
        {
            object v = coreStageHoursForMethod.Invoke(null, new object[] { stage });
            return v is float f ? f : Convert.ToSingle(v);
        }

        /// <summary>当前阶位内经验进度 0..1（按 refined-lent，与 MO 升阶判定同源；失败返回 0）。</summary>
        public static float StageThrough(Pawn pawn)
        {
            if (!StageGateAvailable || !TryGetCore(pawn, out object core))
            {
                return 0f;
            }
            try
            {
                object[] args = { FieldFloat(refinedField, core) - FieldFloat(lentField, core), 0f };
                coreStageAtMethod.Invoke(null, args);
                return args[1] is float t ? t : Convert.ToSingle(args[1]);
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        /// <summary>突破就绪判定：法师 + 未达顶阶 + 当前阶位经验已满（门禁钳顶后即为满）。</summary>
        public static bool BreakthroughReady(Pawn pawn, out string reason)
        {
            reason = null;
            if (!Available || !StageGateAvailable || !TryGetCore(pawn, out object core))
            {
                reason = "MO 数据缺失";
                return false;
            }
            if (!Get(core, isMageGetter, false))
            {
                reason = "该小人尚未觉醒为法师";
                return false;
            }
            float refinedNow = FieldFloat(refinedField, core) - FieldFloat(lentField, core);
            int stage = StageAtRaw(refinedNow);
            if (stage >= coreStageCount - 1)
            {
                reason = "魔核已达最高阶位";
                return false;
            }
            if (refinedNow < HoursTo(stage + 1) - 0.01f)
            {
                reason = "魔核经验未满（继续冥想积累）";
                return false;
            }
            return true;
        }

        /// <summary>魔核突破升一阶（突破物品路径，CompManaBreakthrough 调用）：经验推入下一阶并触发
        /// MO 原生升阶通告（Reached）；通告附赠的阶位法术点立即清零——法术点仅历练等级产出（ManaPointsBridge 口径）。</summary>
        public static bool TryBreakthrough(Pawn pawn, out string failReason)
        {
            if (!BreakthroughReady(pawn, out failReason))
            {
                return false;
            }
            try
            {
                TryGetCore(pawn, out object core);
                float lent = FieldFloat(lentField, core);
                int stage = StageAtRaw(FieldFloat(refinedField, core) - lent);
                refinedField.SetValue(core, lent + HoursTo(stage + 1) + HoursFor(stage + 1) * 0.001f);
                // 升阶通告走 MO 原生 Reached 完整流程：stageSeen 先校正为旧阶（健康档本就是旧阶；
                // 被旧版 StageAtRaw 污染虚高的档借此归位，否则通告被 stage <= stageSeen 吞掉），
                // 且本次跳过门禁钳制——钳制里的 derived>seen 收养会抢先写 stageSeen 吞掉通告
                stageSeenField.SetValue(core, stage);
                try
                {
                    suppressClamp = true;
                    reachedMethod.Invoke(core, null);
                }
                finally
                {
                    suppressClamp = false;
                }
                spellPointsField?.SetValue(core, 0);
                try
                {
                    magicStatChangedMethod?.Invoke(null, null);
                }
                catch (Exception)
                {
                    // stat 刷新失败仅延迟到下次脏标记，不阻塞突破
                }
                return true;
            }
            catch (Exception e)
            {
                failReason = "反射调用失败：" + e.Message;
                Log.Warning("[myModeTest] 魔核突破失败：" + e);
                return false;
            }
        }

        /// <summary>Dev：把当前阶位经验充满（差一丝到下一阶；升阶仍需突破物品）。已满/顶阶返回 false。</summary>
        public static bool DevFillStageExperience(Pawn pawn)
        {
            if (!Available || !StageGateAvailable || !TryGetCore(pawn, out object core)
                || !Get(core, isMageGetter, false))
            {
                return false;
            }
            try
            {
                float lent = FieldFloat(lentField, core);
                float refined = FieldFloat(refinedField, core);
                int stage = StageAtRaw(refined - lent);
                if (stage >= coreStageCount - 1)
                {
                    return false;
                }
                float target = lent + HoursTo(stage + 1) - 0.0001f;
                if (target <= refined)
                {
                    return false;
                }
                refinedField.SetValue(core, target);
                // 充满即立基线：觉醒后尚未冥想过的新核 stageSeen=-1，不立的话首次冥想 Reached
                // 会把「充满后被推过界的阶位」静默收养为基线，升阶门禁形同虚设
                if (stageSeenField.GetValue(core) is int seen && seen < 0)
                {
                    stageSeenField.SetValue(core, stage);
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 魔核经验充满失败：" + e.Message);
                return false;
            }
        }

        /// <summary>突破推阶期间抑制门禁钳制：TryBreakthrough 推入下一阶后调用的 Reached 是 MO 原生
        /// 升阶出口，要让它走完整通告流程，不能被钳制拦截（仅本次调用，finally 复位）。</summary>
        internal static bool suppressClamp;

        /// <summary>升阶门禁钳制（ManaStageGate 的 Reached prefix 对玩家殖民者调用）：refined 不得越过
        /// 当前阶位顶部，冥想经验只积到满槽为止。注意绝不能有 derived&gt;seen 的"跨阶收养"——冥想跨阶那一
        /// tick refined 已被推过界，收养会把顶距跟着上移、钳制形同虚设（2026-12-02「冥想照样升阶」根因）；
        /// 健康旧档 stageSeen 本就与真实阶位同步（MO 每 tick 维护），无需收养，跨界一律钳回。</summary>
        internal static void ClampRefinement(object core)
        {
            if (suppressClamp || !StageGateAvailable || core == null)
            {
                return;
            }
            try
            {
                int seen = stageSeenField.GetValue(core) is int s ? s : -1;
                float refined = FieldFloat(refinedField, core);
                float lent = FieldFloat(lentField, core);
                int derived = StageAtRaw(refined - lent);
                if (seen < 0)
                {
                    // 首次接触：以当前派生阶位立基线（MO 原生首次 Reached 也是静默收养当前阶位），
                    // 但不能裸放行——觉醒新核 stageSeen=-1，DevFill 顶满经验后首次冥想那 tick
                    // refined 已被推过界，放行会把跨界阶位静默收进基线、门禁被永久绕过
                    // （2026-12-02「充满后冥想照样升阶」根因）。立基线后继续走下方钳顶。
                    stageSeenField.SetValue(core, derived);
                    seen = derived;
                }
                if (derived < seen)
                {
                    // stageSeen 虚高修复：殖民者 refined-lent 单调不减（Lend/TakeBack 两字段同增同减），
                    // 派生阶位不可能自然落后于 seen——只会是旧版 StageAtRaw 误读（阶位=round(小时数)）
                    // 污染的存档。回落到真实阶位，否则门禁顶距被虚高的 seen 撑大、突破后 MO 升阶通告
                    // 也被 stage <= stageSeen 永久吞掉
                    stageSeenField.SetValue(core, derived);
                    seen = derived;
                }
                float ceiling = lent + HoursTo(seen + 1) - 0.0001f;
                if (refined > ceiling)
                {
                    refinedField.SetValue(core, ceiling);
                }
            }
            catch (Exception e)
            {
                Log.WarningOnce("[myModeTest] 升阶门禁钳制异常：" + e.Message, 0x4d4d4754);
            }
        }

        /// <summary>打开 MO 魔法面板（图鉴/树窗口入口）。UI 降级时返回 false。</summary>
        public static bool OpenGrimoire(Pawn pawn, string fromTree = null)
        {
            if (!UIAvailable || pawn == null)
            {
                return false;
            }
            try
            {
                grimoireOpenMethod.Invoke(null, new object[] { pawn, fromTree });
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 打开 MO 魔法面板失败：" + e.Message);
                return false;
            }
        }

        /// <summary>打开 MO 亲和树窗口。UI 降级时返回 false。</summary>
        public static bool OpenMagicTree(Pawn pawn, string affinityKey)
        {
            if (!UIAvailable || pawn == null || affinityKey == null)
            {
                return false;
            }
            try
            {
                magicTreeOpenMethod.Invoke(null, new object[] { pawn, affinityKey });
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 打开 MO 亲和树窗口失败：" + e.Message);
                return false;
            }
        }
    }
}
