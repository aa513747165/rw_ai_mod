using System;
using System.Collections.Generic;
using HarmonyLib;
using IsekaiDungeons;
using IsekaiLeveling.MobRanking;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫无上限压缩载体 hediff：severity 直接存累计压缩等级 L（由投入压缩预算点数 ÷ compressionPointsPerUnit 换算）。
    /// 属性倍率由 StatPart_MMTMazeCompression 按 severity 线性计算，无层数/强度上限。
    /// </summary>
    public class Hediff_MMTMazeCompression : Hediff
    {
        public override string LabelInBrackets => "压缩 L" + Severity.ToString("F1");

        public override string TipStringExtra
        {
            get
            {
                MazeCompression.ComputeBonuses(Severity, out float hpMult, out float dmgMult, out float rangedDmgMult, out float cdMult, out float armorAdd);
                return $"迷宫预算压缩强化（等级 L {Severity:F1}）：生命上限 ×{hpMult:F2}、近战伤害 ×{dmgMult:F2}、远程单发伤害 ×{rangedDmgMult:F2}、攻击冷却 ×{cdMult:F3}、利/钝护甲 +{armorAdd:F3}";
            }
        }
    }

    /// <summary>
    /// 迷宫「溢出预算压缩」核心工具（参考 Elite Raid Plus 压缩思路：普通房按原版只数刷怪，把买不完本体的溢出预算压进个体强度）：
    /// 1. SolveLevels 复刻 ERP LevelBudgetSolver 的强度增量两两随机微调分配算法；
    /// 2. AddBudgetPoints 把未花完/装不下 ERP 等级的溢出预算点数 100% 压进 MMT_MazeCompression hediff（无上限）。
    /// </summary>
    public static class MazeCompression
    {
        public const string HediffDefName = "MMT_MazeCompression";

        private static HediffDef cachedDef;
        private static bool defSearched;

        public static HediffDef Def
        {
            get
            {
                if (!defSearched)
                {
                    defSearched = true;
                    cachedDef = DefDatabase<HediffDef>.GetNamedSilentFail(HediffDefName);
                }
                return cachedDef;
            }
        }

        public static bool IsAvailable => Def != null;

        // 当 tick 有效缓存：GetMaxHealth / StatPart 在同一 tick 内会被反复调用，0 级（无压缩 hediff）也缓存；
        // tick 变化即整体清空，不跨 tick 残留且字典大小有界。
        private static Dictionary<Pawn, float> levelTickCache = new Dictionary<Pawn, float>();
        private static int levelCacheTick = -1;

        public static float ToLevel(float budgetPoints)
        {
            return Mathf.Max(0f, budgetPoints) / Mathf.Max(1f, MazeTier.Cfg.compressionPointsPerUnit);
        }

        public static float GetLevel(Pawn p)
        {
            if (p?.health?.hediffSet == null || Def == null)
                return 0f;
            int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (now != levelCacheTick)
            {
                levelCacheTick = now;
                levelTickCache.Clear();
            }
            if (levelTickCache.TryGetValue(p, out float cached))
                return cached;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(Def);
            float level = h != null ? Mathf.Max(0f, h.Severity) : 0f;
            levelTickCache[p] = level;
            return level;
        }

        /// <summary>把压缩预算点数折算成等级 L 累加到目标怪物的压缩 hediff（幂等叠加；返回是否成功投入）。</summary>
        public static bool AddBudgetPoints(Pawn p, float points)
        {
            if (p == null || p.Dead || p.health?.hediffSet == null || points <= 0.01f || Def == null)
                return false;
            try
            {
                float deltaLevel = ToLevel(points);
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(Def);
                float old = h != null ? h.Severity : 0f;
                if (h == null)
                {
                    h = HediffMaker.MakeHediff(Def, p);
                    p.health.AddHediff(h);
                }
                float next = old + deltaLevel;
                if (next <= old && old < Def.maxSeverity)
                    next = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(old) + 1);
                h.Severity = Mathf.Clamp(next, 0f, Def.maxSeverity);
                if (Find.TickManager != null && levelCacheTick == Find.TickManager.TicksGame)
                    levelTickCache.Remove(p);
                return h.Severity > old;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫压缩 hediff 施加失败：" + ex.Message, 0x4D43_0001);
                return false;
            }
        }

        public static void ComputeBonuses(float level, out float hpMult, out float dmgMult, out float rangedDmgMult, out float cdMult, out float armorAdd)
        {
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            float l = Mathf.Max(0f, level);
            hpMult = Mathf.Max(1f, 1f + l * Mathf.Max(0f, cfg.compressionHpPerLevel));
            dmgMult = Mathf.Max(1f, 1f + l * Mathf.Max(0f, cfg.compressionDamagePerLevel));
            rangedDmgMult = Mathf.Max(1f, 1f + l * Mathf.Max(0f, cfg.compressionRangedDamagePerLevel));
            cdMult = Mathf.Max(Mathf.Clamp(cfg.compressionCooldownFloor, 0.01f, 1f), 1f / Mathf.Max(1f, 1f + l * Mathf.Max(0f, cfg.compressionCooldownPerLevel)));
            armorAdd = Mathf.Clamp(l * Mathf.Max(0f, cfg.compressionArmorPerLevel), 0f, Mathf.Max(0f, cfg.compressionMaxArmor));
        }

        private struct IncOption
        {
            public int level;
            public double inc;
            public IncOption(int l, double i) { level = l; inc = i; }
        }

        /// <summary>
        /// 复刻 ERP LevelBudgetSolver（以「相对无压缩本体的强度增量 inc = strengthValue − 1」为权重，0 级增量 0）：
        /// 目标总增量 = count × clamp(levelPool / (count × levelBaseCp), 0, maxInc)，先相邻档比例铺位再两两微调逼近，打乱返回。
        /// 返回每怪分配等级 levels 与对应预算成本 costs（costs[i] = inc_i × levelBaseCp，L0 成本 0）。
        /// </summary>
        public static List<int> SolveLevels(int count, float levelPool, IReadOnlyList<float> strengthRatios,
            int maxLevel, float levelBaseCp, out List<float> costs)
        {
            var rng = new System.Random(Rand.Int);
            maxLevel = Mathf.Max(0, maxLevel);
            float unit = Mathf.Max(1f, levelBaseCp);

            var opts = new List<IncOption> { new IncOption(0, 0.0) };
            if (strengthRatios != null)
            {
                int limit = Mathf.Min(maxLevel, strengthRatios.Count - 1);
                for (int lv = 1; lv <= limit; lv++)
                {
                    float ratio = strengthRatios[lv];
                    if (ratio > 1.01f && !float.IsInfinity(ratio) && !float.IsNaN(ratio))
                        opts.Add(new IncOption(lv, ratio - 1f));
                }
            }
            opts.Sort((a, b) =>
            {
                int c = a.inc.CompareTo(b.inc);
                return c != 0 ? c : a.level.CompareTo(b.level);
            });

            double maxInc = opts.Count > 0 ? opts[opts.Count - 1].inc : 0.0;
            double average = Math.Max(0.0, Math.Min(levelPool / Math.Max(1, count) / unit, maxInc));
            double targetSum = average * count;

            int hi = -1;
            for (int i = 0; i < opts.Count; i++)
                if (opts[i].inc >= average - 1e-9) { hi = i; break; }
            if (hi < 0) hi = opts.Count - 1;
            int lo = Math.Max(0, hi - 1);
            double gap = opts[hi].inc - opts[lo].inc;
            int hiCount = gap > 0 ? Mathf.Clamp(Mathf.RoundToInt((float)(count * (average - opts[lo].inc) / gap)), 0, count) : 0;

            int[] pickedIdx = new int[count];
            for (int i = 0; i < count; i++)
                pickedIdx[i] = i < hiCount ? hi : lo;

            double sumInc = 0;
            for (int i = 0; i < count; i++) sumInc += opts[pickedIdx[i]].inc;

            int maxTries = count > 1 ? Math.Min(count * 4, 2048) : 0;
            for (int t = 0; t < maxTries; t++)
            {
                int a = rng.Next(count);
                int b = rng.Next(count - 1);
                if (b >= a) b++;

                double rest = sumInc - opts[pickedIdx[a]].inc - opts[pickedIdx[b]].inc;
                double bestErr = Math.Abs(sumInc - targetSum);
                int bestA = pickedIdx[a], bestB = pickedIdx[b];
                int tie = 1;
                for (int x = 0; x < opts.Count; x++)
                {
                    for (int y = x; y < opts.Count; y++)
                    {
                        double err = Math.Abs(rest + opts[x].inc + opts[y].inc - targetSum);
                        if (err < bestErr - 1e-7)
                        {
                            bestErr = err;
                            bestA = x;
                            bestB = y;
                            tie = 1;
                        }
                        else if (Math.Abs(err - bestErr) < 1e-7 && rng.Next(tie++) == 0)
                        {
                            bestA = x;
                            bestB = y;
                        }
                    }
                }
                pickedIdx[a] = bestA;
                pickedIdx[b] = bestB;
                sumInc = rest + opts[bestA].inc + opts[bestB].inc;
            }

            var levels = new List<int>(count);
            costs = new List<float>(count);
            for (int i = 0; i < count; i++)
            {
                IncOption o = opts[pickedIdx[i]];
                levels.Add(o.level);
                costs.Add((float)o.inc * unit);
            }
            for (int i = 0; i < count; i++)
            {
                int j = rng.Next(i, count);
                int tl = levels[i]; levels[i] = levels[j]; levels[j] = tl;
                float tc = costs[i]; costs[i] = costs[j]; costs[j] = tc;
            }
            return levels;
        }
    }

    /// <summary>
    /// 压缩 hediff 属性注入 StatPart（挂点见 1.7/Patches/MMT_Patch_MazeCompressionStats.xml）：
    /// 只作用于带 MMT_MazeCompression hediff 的人物个体，按 severity（压缩等级 L）计算冷却/护甲；
    /// 生命上限走 Patch_MazeCompression_BodyPartMaxHealth，近战单发伤害走 Patch_MazeCompression_MeleeDamage
    /// （Thing.TakeDamage 直乘 dmgMult，不塞进 MeleeDamageFactor 以免顶破 MeleeDamageFactor 帽），远程走 Projectile.DamageAmount。
    /// </summary>
    public class StatPart_MMTMazeCompression : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!(req.Thing is Pawn pawn))
                return;
            float l = MazeCompression.GetLevel(pawn);
            if (l <= 0f)
                return;
            MazeCompression.ComputeBonuses(l, out _, out _, out _, out float cdMult, out float armorAdd);
            if (parentStat == StatDefOf.RangedCooldownFactor || parentStat == StatDefOf.MeleeCooldownFactor)
                val *= cdMult;
            else if (parentStat == StatDefOf.ArmorRating_Sharp || parentStat == StatDefOf.ArmorRating_Blunt)
                val += armorAdd;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!(req.Thing is Pawn pawn))
                return null;
            float l = MazeCompression.GetLevel(pawn);
            if (l <= 0f)
                return null;
            MazeCompression.ComputeBonuses(l, out _, out _, out _, out float cdMult, out float armorAdd);
            if (parentStat == StatDefOf.RangedCooldownFactor || parentStat == StatDefOf.MeleeCooldownFactor)
                return $"MMT迷宫压缩 L{l:F1}：攻击冷却 ×{cdMult:F3}";
            if (parentStat == StatDefOf.ArmorRating_Sharp || parentStat == StatDefOf.ArmorRating_Blunt)
                return $"MMT迷宫压缩 L{l:F1}：护甲 +{armorAdd:F3}";
            return null;
        }
    }

    /// <summary>压缩近战伤害：在 Thing.TakeDamage 末端（优先级 -1000，晚于 Isekai 及其它 Mod 的 Priority.Last 前缀）对近战伤害
    /// 乘一次 dmgMult（1 + L × compressionDamagePerLevel），与远程 Projectile.DamageAmount 的 rangedDmgMult 同曲线、同只乘一次。</summary>
    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    public static class Patch_MazeCompression_MeleeDamage
    {
        [HarmonyPriority(-1000)]
        public static void Prefix(ref DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn attacker) || !IsekaiStatCapBridge.IsMeleeDamageInfo(dinfo))
                return;
            float l = MazeCompression.GetLevel(attacker);
            if (l <= 0f)
                return;
            MazeCompression.ComputeBonuses(l, out _, out float dmgMult, out _, out _, out _);
            if (dmgMult > 1f && dinfo.Amount > 0f)
                dinfo.SetAmount(dinfo.Amount * dmgMult);
        }
    }

    /// <summary>压缩生命：直接放大部位最大生命上限（替代旧 IncomingDamageFactor 夹 0.01 导致有效生命封顶 100 倍的方案），与 Isekai 位阶生命 Postfix 乘算叠加。</summary>
    [HarmonyPatch(typeof(BodyPartDef), nameof(BodyPartDef.GetMaxHealth))]
    public static class Patch_MazeCompression_BodyPartMaxHealth
    {
        public static void Postfix(ref float __result, Pawn pawn)
        {
            if (pawn == null || __result <= 0f)
                return;
            float l = MazeCompression.GetLevel(pawn);
            if (l <= 0f)
                return;
            MazeCompression.ComputeBonuses(l, out float hpMult, out _, out _, out _, out _);
            __result *= hpMult;
        }
    }

    /// <summary>压缩远程单发伤害：弹道武器 Projectile.DamageAmount 乘上发射者的远程伤害倍率（与近战同斜率，消除远程怪后期只加血不加伤）。</summary>
    [HarmonyPatch(typeof(Projectile), nameof(Projectile.DamageAmount), MethodType.Getter)]
    public static class Patch_MazeCompression_ProjectileDamage
    {
        // 优先级 -1000：晚于其它 Mod 对 Projectile.DamageAmount 的修改后再乘压缩远程倍率（纯乘算可交换，不重复叠乘）
        [HarmonyPriority(-1000)]
        public static void Postfix(Projectile __instance, ref int __result)
        {
            if (__instance == null || !(__instance.Launcher is Pawn shooter))
                return;
            float l = MazeCompression.GetLevel(shooter);
            if (l <= 0f)
                return;
            MazeCompression.ComputeBonuses(l, out _, out _, out float rangedDmgMult, out _, out _);
            __result = Mathf.Max(1, Mathf.RoundToInt(__result * rangedDmgMult));
        }
    }

}
