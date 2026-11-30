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
        /// <summary>MMT 历练亲和树的 MO 亲和 key（需求 8，ManaTreeInject 注入）。</summary>
        public const string GeneralTreeKey = "MMTGeneral";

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

        private static Type affinitiesType;
        private static PropertyInfo affinitiesAllProp;
        private static MethodInfo affinitiesLabelMethod;

        private static MethodInfo grimoireOpenMethod;
        private static MethodInfo magicTreeOpenMethod;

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
                    Log.Warning("[myModeTest] Mana Odyssey 桥：MO 窗口未找到，面板路由退化为 MMT 历练树窗口。");
                }
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] Mana Odyssey 桥：窗口探测失败：" + e);
            }
            if (Available)
            {
                Log.Message("[myModeTest] Mana Odyssey 桥已连接（UI " + (UIAvailable ? "可用" : "降级") + "）。");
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
                if (!Get(core, isMageGetter, false))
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
                // 强制 Kind=Single：先触发 Kind getter（懒 roll 写 attuneKind 字段），
                // roll 成 Unattuned(0) 时 0 槽无法 Attune，反射改写为 Single(1) 并刷新特质
                // （枚举装箱不能走 Get<int>，必须 KindRaw/Convert）
                int kind = KindRaw(core);
                if (kind == 0)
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
                    failReason = "亲和槽已满（" + AttunedCount(pawn) + "/" + AffinitySlots(pawn) + "），可用职业凭证调谐扩槽";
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
