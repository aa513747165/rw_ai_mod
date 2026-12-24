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
    /// 2. 最终属性输出硬顶（FinalizeValue + GetValue(StatRequest,bool) 双挂，统一 -1000 最低优先级晚于其它 Mod 的 Priority.Last，兼容其它 Mod 的 StatPart/Postfix）：
    ///    移速、全局工作速度、挖矿速度、近战伤害倍率、自然护甲利/钝合并上限、承伤系数合并下限、人物 MarketValue，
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
        /// <summary>跨 Mod 兼容最低优先级：Harmony 数值越小越晚执行，-1000 晚于其它 Mod 常用的 Priority.Last(0)，
        /// 确保 MMT 上限/下限在其它 Mod 的 StatPart 与 Postfix 之后收尾。全部钳制均为幂等纯函数，多点兜底不会重复叠乘。</summary>
        public const int VeryLastPriority = -1000;

        internal static readonly AccessTools.FieldRef<StatWorker, StatDef> StatField =
            AccessTools.FieldRefAccess<StatWorker, StatDef>("stat");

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

        /// <summary>最终派生属性统一钳制（幂等纯函数，兼容所有经 StatWorker 的 Mod 属性注入，敌我同规）。</summary>
        public static void ApplyStatCaps(StatDef stat, ref float val)
        {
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
            else if (stat == StatDefOf.MeleeDamageFactor)
                // 近战伤害属性帽对全部角色生效；迷宫压缩近战加成在 TakeDamage 末端直乘 dmgMult 不占此 Stat，MMT 武器强化走 Tool 伤害不经此 StatDef。
                val = Mathf.Min(val, MMTSettings.IsekaiMaxMeleeDamageFactor);
            else if (stat == StatDefOf.IncomingDamageFactor)
                // 合并承伤系数裸乘链（各 Mod 的 BossRank/词缀/减伤技能/Isekai VIT 等经 IncomingDamageFactor 部分）总帽：默认 ≥0.2。
                val = Mathf.Max(val, MMTSettings.IsekaiMinIncomingDamageFactor);
            else if (stat == StatDefOf.ArmorRating_Sharp || stat == StatDefOf.ArmorRating_Blunt)
                // 人物自身自然护甲层合并上限（汇总各 Mod 的种族基础与 hediff/StatPart 偏移），不动防具单件护甲。
                val = Mathf.Min(val, MMTSettings.IsekaiMaxNaturalArmor);
        }

        /// <summary>近战伤害信息判定：排除 isRanged 伤害与远程武器后，武器 Tool 攻击或近战武器/种族部位来源算近战（排除纯法术 Burn/Bomb 溅射误算）。</summary>
        public static bool IsMeleeDamageInfo(DamageInfo dinfo)
        {
            if (dinfo.Def == null || dinfo.Def.isRanged)
                return false;
            if (dinfo.Tool != null)
                return true;
            ThingDef w = dinfo.Weapon;
            return w != null && (w.IsMeleeWeapon || w.race != null);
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

    /// <summary>最终人物派生属性硬顶（FinalizeValue Postfix + -1000 最低优先级，在全部 StatPart 与 StatDef min/max 之后执行，敌我同规）。</summary>
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.FinalizeValue))]
    public static class Patch_IsekaiCap_PawnStats
    {
        [HarmonyPriority(IsekaiStatCapBridge.VeryLastPriority)]
        public static void Postfix(StatWorker __instance, StatRequest req, ref float val)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || __instance == null || !(req.Thing is Pawn))
                return;
            IsekaiStatCapBridge.ApplyStatCaps(IsekaiStatCapBridge.StatField(__instance), ref val);
        }
    }

    /// <summary>跨 Mod 兼容总出口兜底：其它 Mod 若在 StatWorker.GetValue Postfix 或自定义 StatWorker 后处理里再改属性，
    /// FinalizeValue 上的帽会被绕过。所有 GetStatValue 都汇入 GetValue(StatRequest, bool)，在此以 -1000 最低优先级再做一次
    /// 幂等钳制（同一数值重复 min/max 结果不变），覆盖任意 Mod 的 StatPart、hediff stage、GetValue/FinalizeValue Postfix。</summary>
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new[] { typeof(StatRequest), typeof(bool) })]
    public static class Patch_IsekaiCap_GetValueFinal
    {
        [HarmonyPriority(IsekaiStatCapBridge.VeryLastPriority)]
        public static void Postfix(StatWorker __instance, StatRequest req, ref float __result)
        {
            if (!MMTSettings.IsekaiStatCapEnabled || __instance == null || !(req.Thing is Pawn))
                return;
            IsekaiStatCapBridge.ApplyStatCaps(IsekaiStatCapBridge.StatField(__instance), ref __result);
        }
    }

    /// <summary>Isekai Thing_TakeDamage_Patch 对非玩家派系 MobRank 攻击者的近战伤害二次乘位阶倍率修正：
    /// 位阶伤害倍率已通过 MeleeDamageFactor（StatWorker_GetValueUnfinalized_Patch）作用于近战一次，
    /// TakeDamage 再乘一次会使非人形近战呈位阶平方放大（SSS 精英 2.875²≈8.27 倍）。
    /// 本补丁在 Isekai Prefix 执行前对近战伤害预除同一倍率，使其 Prefix 乘回后净倍率恰为 1（远程弹道不在此列，仍只乘一次）。</summary>
    [HarmonyPatch(typeof(Thing_TakeDamage_Patch), nameof(Thing_TakeDamage_Patch.Prefix))]
    public static class Patch_IsekaiTakeDamageMeleeCancel
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix(ref DamageInfo dinfo)
        {
            if (MobRankStatPatches.IsCalculatingRank || !IsekaiStatCapBridge.IsMeleeDamageInfo(dinfo)
                || !(dinfo.Instigator is Pawn attacker) || (attacker.Faction != null && attacker.Faction.IsPlayer))
            {
                return;
            }
            MobRankComponent mc = MobRankStatPatches.GetMobRankComp(attacker);
            if (mc == null)
                return;
            float num = MobRankUtility.GetRankDamageMultiplier(mc.Rank);
            if (mc.IsElite)
                num *= MobRankStatPatches.EliteStatFactor;
            if (num > 0f && !float.IsNaN(num) && !float.IsInfinity(num) && Mathf.Abs(num - 1f) > 1e-5f)
            {
                dinfo.SetAmount(dinfo.Amount / num);
            }
        }
    }

    /// <summary>人形 HealthScale 上限（全派系含敌对 NPC）。MazeCompression 乘在 GetMaxHealth 而非 HealthScale，故压缩怪不受影响。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.HealthScale), MethodType.Getter)]
    public static class Patch_IsekaiCap_HealthScale
    {
        [HarmonyPriority(IsekaiStatCapBridge.VeryLastPriority)]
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
        [HarmonyPriority(IsekaiStatCapBridge.VeryLastPriority)]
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
        [HarmonyPriority(IsekaiStatCapBridge.VeryLastPriority)]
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
