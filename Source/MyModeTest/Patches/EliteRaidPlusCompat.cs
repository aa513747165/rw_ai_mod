using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Elite Raid Plus 软兼容桥（未安装 ERP 时静默跳过，与 ManaOdysseyCompat 同款反射挂点模式）：
    /// ERP 压缩袭击后在 CompressionBatch.Complete 里逐个 pawn 调 EliteEnhancementService.Apply 挂精英等级，
    /// 本桥 postfix 该入口——增强成功（EnhancementOutcome.Applied）时，按 EDL 位阶 + ERP 精英等级抬档
    /// （tierIndex + erpLevel/2，钳 0~8）对 pawn 的武器/防具做"只升不降"补掷（LootRoll.RollForTier upgradeOnly），
    /// 让 ERP 的溢出转化同时支持 MMT 的装备强化等级+附魔（装备数值向）。开关 eliteRaidPlusBoostEnabled。
    /// </summary>
    public static class EliteRaidPlusCompat
    {
        /// <summary>Mod 构造时调用；ERP 缺席直接返回，不打补丁。</summary>
        public static void TryPatch(Harmony harmony)
        {
            Type svc = AccessTools.TypeByName("EliteRaidPlus.EliteEnhancementService");
            MethodInfo apply = svc != null ? AccessTools.Method(svc, "Apply", new[] { typeof(Pawn), typeof(int) }) : null;
            if (apply == null)
                return;
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(EliteRaidPlusCompat), nameof(PostApply)));
            Log.Message("[myModeTest] Elite Raid Plus 联动已启用：压缩精英装备将补掷 MMT 强化/附魔。");
        }

        // ERP Apply(Pawn, int) 为静态方法，返回 EnhancementOutcome 枚举（无编译期引用，用 object 接）
        public static void PostApply(Pawn pawn, int level, object __result)
        {
            if (!MMTSettings.EliteRaidPlusBoostEnabled || !MMTSettings.LootRollEnabled)
                return;
            if (pawn == null || level <= 0)
                return;
            // 仅增强成功的个体补掷
            if (__result == null || __result.ToString() != "Applied")
                return;
            // 仅敌对派系（复用袭击者判定，世界生成期安全）
            int tierIndex;
            if (!LootRoll.TryRaiderTier(pawn, out tierIndex))
                return;
            // ERP 精英等级抬位阶：每 2 级精英抬 1 档位阶（钳 0~SSS）
            int boosted = UnityEngine.Mathf.Clamp(tierIndex + level / 2, 0, 8);
            ThingWithComps weapon = pawn.equipment != null ? pawn.equipment.Primary : null;
            if (weapon != null)
                LootRoll.RollForTier(weapon, boosted, true);
            if (pawn.apparel == null)
                return;
            var worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
                LootRoll.RollForTier(worn[i], boosted, true);
        }
    }
}
