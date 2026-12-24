using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 精英支援小队（mmt-elite-support-design.md）：历练位阶 ≥ A（tierIndex 5）且殖民地财富 >50 万后，
    /// 敌对玩家的人类派系袭击会额外编入四类专职支援单位——医疗兵/盾牌兵/自爆兵/增益兵。
    /// 出现机制与精英爆破手（EliteBreacher.cs）同款：挂原版袭击生成管线，按财富算名额、
    /// 按 PawnKindDef.combatPower 从袭击点数中预扣（保留下限，总难度不因注入而膨胀）。
    /// 数量曲线：门槛达标后每类 1 名，每 +75 万 +1，每类封顶 2，四类合计 ≤5
    /// （超出按 增益>医疗>盾牌>自爆 优先级裁剪）。开关 eliteSupportEnabled。
    /// 技能授予与携带 Hediff 在注入 Postfix 配发；AI 施法走 Humanlike ThinkTree 注入
    /// （MMT_Patch_EliteSupportThinkTree.xml → JobGiver_MMTEliteAbility，见 EliteSupportAI.cs）。
    /// </summary>
    public static class EliteSupportUtil
    {
        // 注入门槛：位阶 ≥ A + 财富 >50 万（与精英爆破手共用判定 InjectionGateOpen）
        public const int MinTierIndex = 5;
        public const float WealthThreshold = 500000f;
        private const float WealthPerExtra = 750000f;
        private const int MaxPerType = 2;
        private const int MaxTotal = 5;
        // 预扣后给原袭击保留的点数下限（低预算袭击少注入甚至不注入）
        public const float MinRemainingPoints = 200f;

        private static PawnKindDef medicKind;
        private static PawnKindDef shieldbearerKind;
        private static PawnKindDef kamikazeKind;
        private static PawnKindDef warcallerKind;
        public static PawnKindDef MedicKind => medicKind ?? (medicKind = DefDatabase<PawnKindDef>.GetNamed("MMT_EliteMedic"));
        public static PawnKindDef ShieldbearerKind => shieldbearerKind ?? (shieldbearerKind = DefDatabase<PawnKindDef>.GetNamed("MMT_EliteShieldbearer"));
        public static PawnKindDef KamikazeKind => kamikazeKind ?? (kamikazeKind = DefDatabase<PawnKindDef>.GetNamed("MMT_EliteKamikaze"));
        public static PawnKindDef WarcallerKind => warcallerKind ?? (warcallerKind = DefDatabase<PawnKindDef>.GetNamed("MMT_EliteWarcaller"));

        /// <summary>精英注入统一门槛：位阶（EDL 10 天移动平均段位）≥ minTierIndex 且财富 > wealthThreshold。
        /// 无玩家主图视为不达标。精英爆破手与支援小队共用。</summary>
        public static bool InjectionGateOpen(float wealthThreshold, int minTierIndex)
        {
            Map homeMap = Find.AnyPlayerHomeMap;
            if (homeMap == null) return false;
            if (ProgressionProfile.TierOf(homeMap).tierIndex < minTierIndex) return false;
            float wealth = homeMap.wealthWatcher?.WealthTotal ?? 0f;
            return wealth >= wealthThreshold;
        }

        public static bool IsEliteSupport(Pawn pawn) =>
            pawn != null && (pawn.kindDef == MedicKind || pawn.kindDef == ShieldbearerKind
                || pawn.kindDef == KamikazeKind || pawn.kindDef == WarcallerKind);

        /// <summary>单次袭击注入名额（每类）：不达标为 0；达标 1 名，每 +75 万 +1，封顶 2。</summary>
        public static int CountPerType()
        {
            if (!MMTSettings.EliteSupportEnabled) return 0;
            if (!InjectionGateOpen(WealthThreshold, MinTierIndex)) return 0;
            float wealth = Find.AnyPlayerHomeMap.wealthWatcher.WealthTotal;
            return Mathf.Min(1 + (int)((wealth - WealthThreshold) / WealthPerExtra), MaxPerType);
        }

        /// <summary>按优先级（增益>医疗>盾牌>自爆）组装本次注入名单，合计 ≤ MaxTotal。</summary>
        public static List<PawnKindDef> BuildInjectionList()
        {
            int perType = CountPerType();
            List<PawnKindDef> list = new List<PawnKindDef>();
            if (perType <= 0) return list;
            PawnKindDef[] priority = { WarcallerKind, MedicKind, ShieldbearerKind, KamikazeKind };
            foreach (PawnKindDef kind in priority)
                for (int i = 0; i < perType && list.Count < MaxTotal; i++)
                    list.Add(kind);
            return list;
        }

        /// <summary>生成后配发：按单位类型授予技能 + 挂携带 Hediff（个人护盾/自爆触发/光环载体）。</summary>
        public static void SetupElite(Pawn pawn)
        {
            if (pawn?.abilities == null || pawn.kindDef == null) return;
            if (pawn.kindDef == MedicKind)
            {
                GainAbility(pawn, "MMT_EliteSupport_HealSingle");
                GainAbility(pawn, "MMT_EliteSupport_HealGroup");
            }
            else if (pawn.kindDef == ShieldbearerKind)
            {
                AddHediff(pawn, "MMT_Hediff_EliteShieldPersonal");
                GainAbility(pawn, "MMT_EliteSupport_ShieldGroup");
                GainAbility(pawn, "MMT_EliteSupport_ShieldWall");
            }
            else if (pawn.kindDef == KamikazeKind)
            {
                AddHediff(pawn, "MMT_Hediff_EliteKamikaze");
                GainAbility(pawn, "MMT_EliteSupport_Blink");
                GainAbility(pawn, "MMT_EliteSupport_Detonate");
            }
            else if (pawn.kindDef == WarcallerKind)
            {
                AddHediff(pawn, "MMT_Hediff_EliteWarcryAura");
                GainAbility(pawn, "MMT_EliteSupport_Warcry");
            }
        }

        private static void GainAbility(Pawn pawn, string abilityDefName)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(abilityDefName);
            if (def != null && pawn.abilities.GetAbility(def) == null)
                pawn.abilities.GainAbility(def);
        }

        private static void AddHediff(Pawn pawn, string hediffDefName)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(hediffDefName);
            if (def != null)
                pawn.health.AddHediff(def);
        }
    }

    /// <summary>
    /// 精英支援注入补丁：与精英爆破手同款挂在原版小兵生成总出口
    /// （1.7 签名 GeneratePawns(PawnGroupMakerParms, bool)）。前缀按名额预扣点数，
    /// 后缀生成精英追加进袭击名单并配发技能/Hediff（EliteSupportUtil.SetupElite）。
    /// </summary>
    [HarmonyPatch(typeof(PawnGroupMakerUtility), nameof(PawnGroupMakerUtility.GeneratePawns),
        new[] { typeof(PawnGroupMakerParms), typeof(bool) })]
    public static class Patch_EliteSupportRaidInjection
    {
        private static List<PawnKindDef> pending;

        public static void Prefix(PawnGroupMakerParms parms)
        {
            pending = null;
            if (parms == null) return;
            // 仅袭击：raidStrategy 非空（定居点/商队/副本守卫生成为 null）
            if (parms.raidStrategy == null) return;
            // 仅敌对玩家的人类派系（机械/虫族/友军增援排除）
            if (parms.faction == null || !parms.faction.def.humanlikeFaction) return;
            if (!parms.faction.HostileTo(Faction.OfPlayerSilentFail)) return;
            List<PawnKindDef> list = EliteSupportUtil.BuildInjectionList();
            if (list.Count == 0) return;
            // 点数预算兜底：预扣后至少保留下限，不够就从队尾（低优先级=自爆）裁
            while (list.Count > 0
                && parms.points - list.Sum(k => k.combatPower) < EliteSupportUtil.MinRemainingPoints)
                list.RemoveAt(list.Count - 1);
            if (list.Count == 0) return;
            parms.points -= list.Sum(k => k.combatPower);
            pending = list;
        }

        public static void Postfix(PawnGroupMakerParms parms, ref IEnumerable<Pawn> __result)
        {
            if (pending == null || pending.Count == 0 || parms == null) return;
            List<PawnKindDef> kinds = pending;
            pending = null;
            List<Pawn> elites = new List<Pawn>(kinds.Count);
            HashSet<string> labels = new HashSet<string>();
            for (int i = 0; i < kinds.Count; i++)
            {
                Pawn elite = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    kinds[i], parms.faction, PawnGenerationContext.NonPlayer,
                    parms.tile, mustBeCapableOfViolence: true));
                if (elite == null) continue;
                EliteSupportUtil.SetupElite(elite);
                Map homeMap = Find.AnyPlayerHomeMap;
                if (homeMap != null)
                    LootRoll.RollEliteGearForPawn(elite, ProgressionProfile.TierOf(homeMap).tierIndex, false);
                labels.Add(kinds[i].label);
                elites.Add(elite);
            }
            if (elites.Count == 0) return;
            Messages.Message("侦察报告：敌方袭击队伍中混入了精英支援单位（" + string.Join("、", labels) + "），优先点杀支援单位可以瓦解他们的攻势！",
                MessageTypeDefOf.NegativeEvent, false);
            __result = __result.Concat(elites);
        }
    }
}
