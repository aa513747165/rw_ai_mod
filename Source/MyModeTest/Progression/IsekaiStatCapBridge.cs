using System;
using HarmonyLib;
using IsekaiLeveling;
using IsekaiLeveling.MobRanking;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Isekai 属性爆炸防卡顿上限桥（敌我同规，方案 B：不封顶 Isekai 镜像等级显示值，只限六维与最终派生属性）：
    /// 1. 六维上限：开启时把 Isekai 内存中的 MaxStatCap 设为 MMT 设定值（不写 Isekai 配置盘），并在 CompTickRare 与
    ///    同步等级时对全部小人（含敌对 NPC）与生物六维做向下钳制；不动 availableStatPoints、星座节点与历练池。
    /// 2. 最终属性输出硬顶（StatWorker.FinalizeValue Priority.Last：1.7 的 StatPart.TransformValue 在 FinalizeValue 内执行，此处才是全部 StatPart 之后的总闸）：移速、全局工作速度、挖矿速度、近战伤害倍率、人物 MarketValue，
    ///    全部只降不升（不抬高被控制/致残压到 0 的移速与工作速度），防止高等级线性项 + 对数软帽叠加后引发寻路/岗位重扫风暴。
    /// 3. 生命与射程：人形 HealthScale 上限、非迷宫压缩人形单部位生命上限（防止机械体/生物/被动叠加爆血与 RoundToInt 溢出），
    ///    以及远程武器射程硬顶（只降不升，不覆盖雾天天气上限）。
    /// 4. 机械体/驯服生物无软帽线性倍率单独封顶，避免机械体 3000% 护甲、数十倍伤害与投射物伤害 int 溢出。
    /// 总开关 MMTSettings.IsekaiStatCapEnabled 关闭时全部补丁第一行短路，MaxStatCap 恢复原值。
    /// </summary>
    public static class IsekaiStatCapBridge
    {
        // 机械体/生物二级倍率固定安全帽（主属性帽在设置页开放滑条；这些为防数值失控兜底常量）
        public const float MechHealthMultCap = 20f;
        public const float MechDamageMultCap = 10f;
        public const float MechArmorOffsetCap = 0.5f;
        public const float RangedDamageMultCap = 8f;

        private static int originalMaxStatCap = 9999;
        private static bool mmtOverridesMaxStatCap = false;

        public static void ApplySettings()
        {
            try
            {
                if (IsekaiMod.Settings == null)
                    return;
                if (MMTSettings.IsekaiStatCapEnabled)
                {
                    if (!mmtOverridesMaxStatCap)
                    {
                        originalMaxStatCap = IsekaiMod.Settings.MaxStatCap;
                        mmtOverridesMaxStatCap = true;
                    }
                    IsekaiMod.Settings.MaxStatCap = MMTSettings.IsekaiMaxStat;
                    ClampLoadedPawnsSixStats();
                }
                else if (mmtOverridesMaxStatCap)
                {
                    IsekaiMod.Settings.MaxStatCap = originalMaxStatCap;
                    mmtOverridesMaxStatCap = false;
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[myModeTest] 应用 Isekai 属性上限失败：" + ex.Message, 0x4D53_0001);
            }
        }

        /// <summary>六维向下钳制到当前上限（不低于 1，不抬高低数值，不动未分配点）。返回是否有改动。</summary>
        public static bool ClampSixStats(IsekaiStatAllocation stats)
        {
            if (stats == null || !MMTSettings.IsekaiStatCapEnabled)
                return false;
            int cap = MMTSettings.IsekaiMaxStat;
            bool changed = false;
            changed |= ClampField(v => stats.strength = v, stats.strength, cap);
            changed |= ClampField(v => stats.dexterity = v, stats.dexterity, cap);
            changed |= ClampField(v => stats.vitality = v, stats.vitality, cap);
            changed |= ClampField(v => stats.intelligence = v, stats.intelligence, cap);
            changed |= ClampField(v => stats.wisdom = v, stats.wisdom, cap);
            changed |= ClampField(v => stats.charisma = v, stats.charisma, cap);
            return changed;
        }

        private static bool ClampField(Action<int> setter, int value, int cap)
        {
            int target = Mathf.Clamp(value, 1, cap);
            if (target == value)
                return false;
            setter(target);
            return true;
        }

        private static void ClampLoadedPawnsSixStats()
        {
            if (Current.Game == null || Find.Maps == null)
                return;
            for (int m = 0; m < Find.Maps.Count; m++)
            {
                Map map = Find.Maps[m];
                if (map?.mapPawns == null)
                    continue;
                var pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                    ClampPawnComps(pawns[i]);
            }
        }

        private static void ClampPawnComps(Pawn pawn)
        {
            if (pawn == null)
                return;
            try
            {
                IsekaiComponent ic = IsekaiComponent.GetCached(pawn) ?? pawn.TryGetComp<IsekaiComponent>();
                if (ic?.stats != null && ClampSixStats(ic.stats))
                    ic.InvalidateStatCache();
                MobRankComponent mc = pawn.TryGetComp<MobRankComponent>();
                if (mc?.stats != null)
                    ClampSixStats(mc.stats);
            }
            catch (Exception)
            {
                // 单个角色钳制失败不影响其余角色
            }
        }
    }

    [HarmonyPatch(typeof(Game), nameof(Game.FinalizeInit))]
    public static class Patch_IsekaiCap_FinalizeInit
    {
        public static void Postfix()
        {
            IsekaiStatCapBridge.ApplySettings();
        }
    }

    /// <summary>周期兜底钳制全部人形小人的 Isekai 六维（含敌对/中立 NPC，防旧档、CharacterEditor 或 Dev 直改字段绕过 SetStat）。</summary>
    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.CompTickRare))]
    public static class Patch_IsekaiCap_IsekaiRareTick
    {
        [HarmonyPriority(Priority.Low)]
        public static void Postfix(IsekaiComponent __instance)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || __instance?.stats == null)
                return;
            Pawn pawn = __instance.Pawn;
            if (pawn == null || pawn.Dead)
                return;
            if (IsekaiStatCapBridge.ClampSixStats(__instance.stats))
                __instance.InvalidateStatCache();
        }
    }

    /// <summary>周期兜底钳制生物 MobRankComponent 六维（含敌我动物/生物），让无软帽的 ScaledMult 公式输入保持有界。</summary>
    [HarmonyPatch(typeof(MobRankComponent), nameof(MobRankComponent.CompTickRare))]
    public static class Patch_IsekaiCap_MobRareTick
    {
        [HarmonyPriority(Priority.Low)]
        public static void Postfix(MobRankComponent __instance)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || __instance?.stats == null)
                return;
            Pawn pawn = __instance.Pawn;
            if (pawn == null || pawn.Dead)
                return;
            IsekaiStatCapBridge.ClampSixStats(__instance.stats);
        }
    }

    /// <summary>最终人物派生属性硬顶（FinalizeValue Postfix + Priority.Last 在全部 StatPart、postProcessCurve 与 StatDef min/max 之后执行，敌我同规）。</summary>
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.FinalizeValue))]
    public static class Patch_IsekaiCap_PawnStats
    {
        private static readonly AccessTools.FieldRef<StatWorker, StatDef> StatField =
            AccessTools.FieldRefAccess<StatWorker, StatDef>("stat");

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(StatWorker __instance, StatRequest req, ref float val)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || __instance == null)
                return;
            if (!(req.Thing is Pawn pawn) || pawn == null)
                return;
            StatDef stat = StatField(__instance);
            if (stat == null)
                return;
            if (float.IsNaN(val) || float.IsInfinity(val))
            {
                val = 1f;
                return;
            }

            if (stat == StatDefOf.MoveSpeed)
                val = Mathf.Min(val, MMTSettings.IsekaiMaxMoveSpeed);
            else if (stat == StatDefOf.WorkSpeedGlobal)
                val = Mathf.Min(val, MMTSettings.IsekaiMaxWorkSpeedGlobal);
            else if (stat == StatDefOf.MiningSpeed)
                val = Mathf.Min(val, MMTSettings.IsekaiMaxMiningSpeed);
            else if (stat == StatDefOf.MarketValue)
                val = Mathf.Clamp(val, 0f, MMTSettings.IsekaiMaxPawnMarketValue);
            else if (stat == StatDefOf.MeleeDamageFactor && MazeCompression.GetLevel(pawn) <= 0f)
                // 近战伤害帽只限普通角色；带 MMT 迷宫压缩的怪保留无上限压缩伤害。MMT 武器强化走 Tool 伤害不经此 StatDef。
                val = Mathf.Min(val, MMTSettings.IsekaiMaxMeleeDamageFactor);
        }
    }

    /// <summary>人形 HealthScale 上限（全派系含敌对 NPC）。MazeCompression 乘在 GetMaxHealth 而非 HealthScale，故压缩怪不受影响。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.HealthScale), MethodType.Getter)]
    public static class Patch_IsekaiCap_HealthScale
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn __instance, ref float __result)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || __instance?.RaceProps == null || !__instance.RaceProps.Humanlike)
                return;
            if (float.IsNaN(__result) || float.IsInfinity(__result))
                __result = 1f;
            __result = Mathf.Clamp(__result, 0.05f, MMTSettings.IsekaiMaxHealthScale);
        }
    }

    /// <summary>非迷宫压缩人形单部位最大生命上限，保持整数 HP，防生命叠乘失控与 RoundToInt 溢出（对非人形 Boss 不干预）。</summary>
    [HarmonyPatch(typeof(BodyPartDef), nameof(BodyPartDef.GetMaxHealth))]
    public static class Patch_IsekaiCap_BodyPartMaxHealth
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(ref float __result, Pawn pawn)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || pawn?.RaceProps == null || !pawn.RaceProps.Humanlike || __result <= 1f)
                return;
            if (MazeCompression.GetLevel(pawn) > 0f)
                return;
            if (float.IsNaN(__result) || float.IsInfinity(__result))
            {
                __result = 1f;
                return;
            }
            __result = Mathf.Clamp(Mathf.Round(__result), 1f, MMTSettings.IsekaiMaxBodyPartHealth);
        }
    }

    /// <summary>装备远程武器射程硬顶（含敌方远程 NPC；近战、技能与生物天生喷吐不动；只降不升故不会抬高雾天上限）。</summary>
    [HarmonyPatch(typeof(VerbProperties), nameof(VerbProperties.AdjustedRange), typeof(Verb), typeof(Thing))]
    public static class Patch_IsekaiCap_RangedRange
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(VerbProperties __instance, Verb ownerVerb, ref float __result)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || __instance == null || __instance.IsMeleeAttack)
                return;
            if (ownerVerb?.EquipmentSource?.def == null || !ownerVerb.EquipmentSource.def.IsRangedWeapon)
                return;
            if (float.IsNaN(__result) || float.IsInfinity(__result) || __result <= 0f)
                return;
            __result = Mathf.Min(__result, MMTSettings.IsekaiMaxRangedRange);
        }
    }

    [HarmonyPatch(typeof(MechScalingSystem), nameof(MechScalingSystem.GetMechHealthMultiplier))]
    public static class Patch_IsekaiCap_MechHealthMult
    {
        public static void Postfix(ref float __result)
        {
            if (MMTSettings.IsekaiStatCapEnabled)
                __result = float.IsNaN(__result) || float.IsInfinity(__result) ? 1f : Mathf.Clamp(__result, 1f, IsekaiStatCapBridge.MechHealthMultCap);
        }
    }

    [HarmonyPatch(typeof(MechScalingSystem), nameof(MechScalingSystem.GetMechDamageMultiplier))]
    public static class Patch_IsekaiCap_MechDamageMult
    {
        public static void Postfix(ref float __result)
        {
            if (MMTSettings.IsekaiStatCapEnabled)
                __result = float.IsNaN(__result) || float.IsInfinity(__result) ? 1f : Mathf.Clamp(__result, 1f, IsekaiStatCapBridge.MechDamageMultCap);
        }
    }

    [HarmonyPatch(typeof(MechScalingSystem), nameof(MechScalingSystem.GetMechArmorOffset))]
    public static class Patch_IsekaiCap_MechArmorOffset
    {
        public static void Postfix(ref float __result)
        {
            if (MMTSettings.IsekaiStatCapEnabled)
                __result = float.IsNaN(__result) || float.IsInfinity(__result) ? 0f : Mathf.Clamp(__result, 0f, IsekaiStatCapBridge.MechArmorOffsetCap);
        }
    }

    [HarmonyPatch(typeof(RangedDamageScaling), nameof(RangedDamageScaling.GetMechRangedMult))]
    public static class Patch_IsekaiCap_MechRangedMult
    {
        public static void Postfix(ref float __result)
        {
            if (MMTSettings.IsekaiStatCapEnabled)
                __result = float.IsNaN(__result) || float.IsInfinity(__result) ? 1f : Mathf.Clamp(__result, 1f, IsekaiStatCapBridge.RangedDamageMultCap);
        }
    }

    [HarmonyPatch(typeof(RangedDamageScaling), nameof(RangedDamageScaling.GetCreatureRangedMult))]
    public static class Patch_IsekaiCap_CreatureRangedMult
    {
        public static void Postfix(ref float __result)
        {
            if (MMTSettings.IsekaiStatCapEnabled)
                __result = float.IsNaN(__result) || float.IsInfinity(__result) ? 1f : Mathf.Clamp(__result, 1f, IsekaiStatCapBridge.RangedDamageMultCap);
        }
    }
}
