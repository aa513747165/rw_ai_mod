using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 历练池统一（mmt-mo-magic-panel-design.md §八，需求 10；2026-12-02 改：法术点仅历练等级产出）：
    // 天赋点与 MO 法术点统一为「历练池」（CompPawnProgress.talentPoints），不改 MO 内部逻辑，
    // 只在读写边界挂 Harmony patch，全部按玩家派系分流，NPC 训练（TrainAsNpc/Spend 直读字段）不受影响：
    // · 获取清零（sweep）：Begin/GainPoints postfix——把 spellPoints 字段当前值直接清零（不并入历练池），
    //   天然覆盖全部获取路径（初始点/阶位点/冥想/施法计数/Dev），MO 何时给点无需关心；
    //   殖民者法术点唯一来源 = 历练升级每级 +1（CompPawnProgress.AddXp）；
    // · 显示走池：SpellPoints getter postfix——殖民者返回历练池（MO 树窗口钱袋/图鉴全显示历练池）；
    // · 扣除物化：Learn/LearnForged prefix 把字段物化为历练池当前值，postfix 把余额写回并清零，
    //   MO 自己的余额检查与扣费原样运行，实际扣的是历练池；
    // · 删除返还：ForgetForged（锻造台删除自定义法术）postfix 把 MO 退还的点并入历练池。
    // 施法经验：反射订阅 MO 公开静态事件 CompManaCore.SpellCast，按法术 tier 给历练 XP（零 patch）。

    public static class ManaPointsBridge
    {
        private static bool patched;
        private static FieldInfo spellPointsField;
        private static FieldInfo tierField;

        /// <summary>物化期间的 sweep 抑制：MO 的 Learn/LearnForged 体内第一步就调 Begin()，
        /// 若照常归池会把刚物化的点数并回历练池并清空字段，随后 MO 扣费变负、写回时历练池被钳到 0
        /// （2026-12-01「点任意 MO 天赋消耗所有法术点」根因）。</summary>
        private static bool suppressSweep;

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
                MethodInfo begin = AccessTools.Method(coreType, "Begin");
                MethodInfo gainPoints = AccessTools.Method(coreType, "GainPoints");
                MethodInfo spellPointsGetter = AccessTools.PropertyGetter(coreType, "SpellPoints");
                MethodInfo learn = AccessTools.Method(coreType, "Learn");
                MethodInfo learnForged = AccessTools.Method(coreType, "LearnForged");
                MethodInfo forgetForged = AccessTools.Method(coreType, "ForgetForged");
                spellPointsField = AccessTools.Field(coreType, "spellPoints");
                if (begin == null || gainPoints == null || spellPointsGetter == null
                    || learn == null || learnForged == null || forgetForged == null || spellPointsField == null)
                {
                    Log.Warning("[myModeTest] 历练池桥：MO 点数成员缺失（版本变动？），跳过。");
                    return;
                }
                HarmonyMethod sweep = new HarmonyMethod(typeof(ManaPointsBridge), nameof(SweepPostfix));
                harmony.Patch(begin, postfix: sweep);
                harmony.Patch(gainPoints, postfix: sweep);
                harmony.Patch(spellPointsGetter, postfix: new HarmonyMethod(typeof(ManaPointsBridge), nameof(DisplayPostfix)));
                HarmonyMethod matPre = new HarmonyMethod(typeof(ManaPointsBridge), nameof(MaterializePrefix));
                HarmonyMethod matPost = new HarmonyMethod(typeof(ManaPointsBridge), nameof(WriteBackPostfix));
                harmony.Patch(learn, prefix: matPre, postfix: matPost);
                harmony.Patch(learnForged, prefix: matPre, postfix: matPost);
                harmony.Patch(forgetForged, postfix: new HarmonyMethod(typeof(ManaPointsBridge), nameof(RefundPostfix)));
                SubscribeSpellCast(coreType);
                patched = true;
                Log.Message("[myModeTest] 历练池统一已应用（MO 法术点获取清零，殖民者仅历练等级给点）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 历练池桥补丁失败：" + e);
            }
        }

        /// <summary>施法经验：订阅 MO 静态事件 CompManaCore.SpellCast（Action&lt;Pawn, SpellDef&gt;）。</summary>
        private static void SubscribeSpellCast(Type coreType)
        {
            try
            {
                EventInfo evt = coreType.GetEvent("SpellCast", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                Type spellDefType = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.SpellDef");
                tierField = AccessTools.Field(spellDefType, "tier");
                if (evt == null || tierField == null)
                {
                    Log.Warning("[myModeTest] 施法经验订阅：SpellCast 事件或 SpellDef.tier 缺失，跳过（仅少施法经验）。");
                    return;
                }
                // 方法签名 (Pawn, object)，委托参数逆变成立（object 接受 SpellDef）
                Delegate handler = Delegate.CreateDelegate(evt.EventHandlerType,
                    typeof(ManaPointsBridge).GetMethod(nameof(OnSpellCast), BindingFlags.NonPublic | BindingFlags.Static));
                evt.AddEventHandler(null, handler);
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 施法经验订阅失败：" + e.Message);
            }
        }

        /// <summary>MO 法术施放事件：按法术 tier 给历练 XP（Novice=0 起，每阶 +10）。</summary>
        private static void OnSpellCast(Pawn pawn, object spell)
        {
            if (pawn == null || spell == null)
            {
                return;
            }
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
            {
                return;
            }
            int tier = 0;
            try
            {
                tier = tierField.GetValue(spell) is int t ? t : Convert.ToInt32(tierField.GetValue(spell));
            }
            catch (Exception)
            {
                // tier 读取失败按 0 计
            }
            comp.AddXp(15f + 10f * tier);
        }

        private static CompPawnProgress ColonistComp(object core)
        {
            ThingComp comp = core as ThingComp;
            Pawn pawn = comp?.parent as Pawn;
            if (pawn?.Faction == null || !pawn.Faction.IsPlayer)
            {
                return null;
            }
            return CompPawnProgress.Get(pawn);
        }

        private static int ReadPoints(object core)
        {
            try
            {
                return spellPointsField.GetValue(core) is int n ? n : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static void WritePoints(object core, int value)
        {
            try
            {
                spellPointsField.SetValue(core, value);
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 历练池写回失败：" + e.Message);
            }
        }

        /// <summary>获取清零：Begin/GainPoints 出口把 MO 侧法术点直接清零——2026-12-02 起殖民者法术点
        /// 只允许历练等级产出（升级每级 +1），MO 的任何给点（初始/阶位/冥想/施法）全部丢弃。
        /// Learn 物化期间（suppressSweep）跳过——那时 Begin() 的调用只是 MO 学习体内步骤，点数不是新获取。</summary>
        private static void SweepPostfix(object __instance)
        {
            if (suppressSweep)
            {
                return;
            }
            if (ColonistComp(__instance) == null)
            {
                return;
            }
            if (ReadPoints(__instance) != 0)
            {
                WritePoints(__instance, 0);
            }
        }

        /// <summary>显示走池：MO 界面看到的法术点 = 历练池。</summary>
        private static void DisplayPostfix(object __instance, ref int __result)
        {
            CompPawnProgress comp = ColonistComp(__instance);
            if (comp != null)
            {
                __result = comp.talentPoints;
            }
        }

        /// <summary>扣除物化：Learn/LearnForged 入口把字段填成历练池当前值（MO 原样检查与扣费），
        /// 同时压住 sweep（MO 学习体内会调 Begin()）。</summary>
        private static void MaterializePrefix(object __instance)
        {
            CompPawnProgress comp = ColonistComp(__instance);
            if (comp != null)
            {
                suppressSweep = true;
                WritePoints(__instance, comp.talentPoints);
            }
        }

        /// <summary>扣除物化：出口把字段余额（不小于 0）写回历练池并清零，解除 sweep 抑制。</summary>
        private static void WriteBackPostfix(object __instance)
        {
            try
            {
                CompPawnProgress comp = ColonistComp(__instance);
                if (comp == null)
                {
                    return;
                }
                int left = ReadPoints(__instance);
                comp.talentPoints = left > 0 ? left : 0;
                WritePoints(__instance, 0);
                // 扣除物化写回同步历练点基线（正常为扣点负增量，不发属性点）
                IsekaiStatPointBridge.SyncFromTalentPool(comp.Pawn);
            }
            finally
            {
                suppressSweep = false;
            }
        }

        /// <summary>自定义法术删除返还（2026-12-02 需求）：MO 原生 ForgetForged 把返还点加进 spellPoints 字段
        /// （其体内 Begin 已被 sweep 清零，字段里只剩本次返还）。殖民者在此并入历练池并清零字段——
        /// 不拦的话返还点留在字段里：显示走历练池永远看不见，下次 Learn 物化直接覆盖、Begin sweep 清零，白删。
        /// 2026-12-22 属性点绑定口径：该退款属于洗点返还，在抑制期内并入并推进基线，不重复发 Isekai 属性点。</summary>
        private static void RefundPostfix(object __instance)
        {
            CompPawnProgress comp = ColonistComp(__instance);
            if (comp == null)
            {
                return;
            }
            int refund = ReadPoints(__instance);
            if (refund <= 0)
            {
                return;
            }
            IsekaiStatPointBridge.PushSuppress();
            try
            {
                comp.talentPoints += refund;
                WritePoints(__instance, 0);
                IsekaiStatPointBridge.SyncFromTalentPool(comp.Pawn);
            }
            finally
            {
                IsekaiStatPointBridge.PopSuppress();
            }
        }
    }
}
