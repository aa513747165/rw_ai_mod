using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 锻造台 look 过滤（2026-12-02 需求）：MO 锻造台的 look 图标条（Spellforge.LooksOf）枚举该亲和全部
    // 「朴素形态」法术，不校验是否已学——look 虽只借外观/steps/伤害类型（强度由配方 tier 决定，MO 原设定），
    // 但用户要求未激活技能不可选。
    // 挂点选择：不碰 MO 内部缓存（LooksOf 按 亲和+形态 缓存全量表），postfix 返回过滤后的副本——
    // 图标条绘制（BuildShape）、点击命中（IdLook 索引）、形态导航计数（navOk）、自动挑选
    // （NearestLook/FirstForm，含构造期 Default 配方）全都走同一调用点，过滤后索引天然对齐。
    // 小人来源双保险：窗口入栈后从 WindowStack 反射 pawn 字段；构造期内（Default 在入栈前跑）
    // 由构造函数 prefix 暂存、PostClose 清除。已锻好的旧法术不受影响（合成器不过滤，只滤新选择）。
    // 过滤后某形态全空：图标条留空、导航禁用该形态、刻录走 MO 原生 MO_Forge_No_Look 提示，无需额外兜底。
    //
    // 亲和 medallion 条过滤（2026-12-02 需求「只显示已学的」）：Spellforge.Own 是窗口亲和选项的唯一来源，
    // postfix 只留「有已学朴素形态法术」的亲和——觉醒但一个法术都没学的亲和不列（选了也拿不到 look）。
    // Own 也被 Window_MagicTree 用于树页签选择器，全局过滤会让未学亲和永远学不了，
    // 故仅锻造窗口上下文（CurrentForgePawn() == pawn）才过滤；过滤后全空退回原表，避免窗口无亲和可用。

    /// <summary>MO 锻造台 look 过滤：殖民者只列出已学习（LevelOf&gt;0）的法术外观。</summary>
    public static class ManaForgeFilter
    {
        private static bool patched;
        private static Type windowType;
        private static Type spellDefType;
        private static Type formType;
        private static FieldInfo pawnField;
        private static MethodInfo levelOfMethod;
        private static MethodInfo looksOfMethod;

        /// <summary>构造期暂存的锻造小人（Default 配方在窗口入栈前生成）。</summary>
        private static Pawn ctorPawn;

        /// <summary>桥探测成功才挂载；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null || !ManaOdysseyBridge.Available)
            {
                return;
            }
            try
            {
                Type spellforge = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Forge.Spellforge");
                windowType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Hud.Window_Spellforge");
                spellDefType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.SpellDef");
                formType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Forge.Form");
                MethodInfo looksOf = AccessTools.Method(spellforge, "LooksOf");
                MethodInfo own = AccessTools.Method(spellforge, "Own");
                levelOfMethod = AccessTools.Method(ManaOdysseyBridge.CoreType, "LevelOf", new[] { spellDefType });
                pawnField = AccessTools.Field(windowType, "pawn");
                ConstructorInfo ctor = AccessTools.Constructor(windowType, new[] { typeof(Pawn) });
                MethodInfo postClose = AccessTools.Method(windowType, "PostClose");
                if (spellforge == null || windowType == null || spellDefType == null || formType == null
                    || looksOf == null || own == null || levelOfMethod == null || pawnField == null
                    || ctor == null || postClose == null)
                {
                    Log.Warning("[myModeTest] 锻造台 look 过滤：MO 成员缺失（版本变动？），跳过。");
                    return;
                }
                looksOfMethod = looksOf;
                harmony.Patch(looksOf, postfix: new HarmonyMethod(typeof(ManaForgeFilter), nameof(LooksOfPostfix)));
                harmony.Patch(own, postfix: new HarmonyMethod(typeof(ManaForgeFilter), nameof(OwnPostfix)));
                harmony.Patch(ctor, prefix: new HarmonyMethod(typeof(ManaForgeFilter), nameof(CtorPrefix)));
                harmony.Patch(postClose, postfix: new HarmonyMethod(typeof(ManaForgeFilter), nameof(ClosePostfix)));
                patched = true;
                Log.Message("[myModeTest] 锻造台 look 过滤已应用（殖民者仅已学习法术/亲和可选）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 锻造台 look 过滤补丁失败：" + e);
            }
        }

        /// <summary>构造函数 prefix：窗口入栈前记下小人（构造期内 Default 配方会调 LooksOf）。</summary>
        private static void CtorPrefix(Pawn pawn)
        {
            ctorPawn = pawn;
        }

        /// <summary>PostClose postfix：清掉构造期暂存（窗口栈扫描是主路径，这里只兜构造期）。</summary>
        private static void ClosePostfix()
        {
            ctorPawn = null;
        }

        /// <summary>当前打开锻造窗口的小人：优先窗口栈扫描（反射 pawn 字段），构造期回落暂存值。
        /// 非玩家殖民者返回 null（不过滤）。</summary>
        private static Pawn CurrentForgePawn()
        {
            if (Find.WindowStack != null)
            {
                IList<Window> ws = Find.WindowStack.Windows;
                for (int i = 0; i < ws.Count; i++)
                {
                    if (windowType.IsInstanceOfType(ws[i]) && pawnField.GetValue(ws[i]) is Pawn p)
                    {
                        return p;
                    }
                }
            }
            return ctorPawn;
        }

        private static int LevelOfRaw(object core, object spell)
        {
            try
            {
                return levelOfMethod.Invoke(core, new[] { spell }) is int n ? n : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>LooksOf postfix：殖民者锻造期间返回「已学习」过滤副本（不动 MO 缓存的全量表）。</summary>
        private static void LooksOfPostfix(ref object __result)
        {
            try
            {
                if (!(__result is IEnumerable src))
                {
                    return;
                }
                Pawn pawn = CurrentForgePawn();
                if (pawn?.Faction == null || !pawn.Faction.IsPlayer)
                {
                    return;
                }
                if (!ManaOdysseyBridge.TryGetCore(pawn, out object core))
                {
                    return;
                }
                IList filtered = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(spellDefType));
                foreach (object s in src)
                {
                    if (LevelOfRaw(core, s) > 0)
                    {
                        filtered.Add(s);
                    }
                }
                __result = filtered;
            }
            catch (Exception e)
            {
                Log.WarningOnce("[myModeTest] 锻造台 look 过滤异常：" + e.Message, 0x4d46544c);
            }
        }

        /// <summary>Own postfix（仅锻造窗口上下文）：亲和 medallion 条只留「有已学朴素形态法术」的亲和。
        /// 魔法树窗口的亲和选择器也调 Own，但那时无锻造窗口上下文（CurrentForgePawn() != pawn），不受影响。
        /// 过滤后全空退回原表——一个都没学时让 MO 原生空 look 提示兜底，别让窗口没有任何亲和。</summary>
        private static void OwnPostfix(Pawn pawn, ref List<string> __result)
        {
            try
            {
                if (__result == null || __result.Count <= 1 || pawn == null || pawn != CurrentForgePawn())
                {
                    return;
                }
                if (pawn.Faction == null || !pawn.Faction.IsPlayer || !ManaOdysseyBridge.TryGetCore(pawn, out object core))
                {
                    return;
                }
                var kept = new List<string>();
                for (int i = 0; i < __result.Count; i++)
                {
                    if (HasLearnedPlain(core, __result[i]))
                    {
                        kept.Add(__result[i]);
                    }
                }
                if (kept.Count > 0)
                {
                    __result = kept;
                }
            }
            catch (Exception e)
            {
                Log.WarningOnce("[myModeTest] 锻造台亲和过滤异常：" + e.Message, 0x4d46544f);
            }
        }

        /// <summary>该亲和是否有至少一个已学习的朴素形态法术。判定与 look 过滤同源但不依赖窗口上下文：
        /// 即使 LooksOf 未经本桥 postfix 过滤，这里仍逐条复检 LevelOf，结果确定。
        /// LooksOf 由 MO 按 亲和+形态 缓存，10 形态 × 亲和的开销只在 Own 调用点（开窗/加链节）发生，可忽略。</summary>
        private static bool HasLearnedPlain(object core, string affinity)
        {
            foreach (object form in Enum.GetValues(formType))
            {
                if (looksOfMethod.Invoke(null, new[] { affinity, form }) is IEnumerable list)
                {
                    foreach (object s in list)
                    {
                        if (LevelOfRaw(core, s) > 0)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
