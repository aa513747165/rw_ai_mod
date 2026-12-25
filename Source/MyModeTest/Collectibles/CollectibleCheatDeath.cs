using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 超凡免死、灵盾承伤吸收、棱镜反伤与相位闪烁受击被动补丁。
    /// 免死用 Priority.First 先于生命备份核心 StateBackup 判断，避免重复消耗；非玩家派系不触发。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    [HarmonyPriority(Priority.First)]
    public static class CollectibleCheatDeathPatch
    {
        public static bool Prefix(Pawn __instance)
        {
            Pawn pawn = __instance;
            if (pawn == null || pawn.Dead || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
                return true;
            bool friendly = (pawn.Faction != null && pawn.Faction.IsPlayer) || pawn.IsColonistPlayerControlled;
            if (!friendly)
                return true;

            // 1. 超凡基因免死
            if (pawn.genes?.GenesListForReading != null)
            {
                foreach (Gene gene in pawn.genes.GenesListForReading.ToList())
                {
                    if (gene is ArchiteGene ag && ag.Ext != null && ag.Ext.cheatDeathKind > 0 && ag.charges > 0)
                    {
                        ag.charges--;
                        TriggerCheatDeath(pawn, ag.Ext.cheatDeathKind, "超凡基因「" + ag.def.label + "」");
                        return false;
                    }
                }
            }

            // 2. 超凡植入物免死
            if (pawn.health?.hediffSet != null)
            {
                foreach (Hediff h in pawn.health.hediffSet.hediffs)
                {
                    if (h is Hediff_ArchiteImplant ai && ai.Ext != null && ai.Ext.cheatDeathKind > 0
                        && (ai.Ext.maxCharges <= 0 || ai.charges > 0))
                    {
                        if (ai.Ext.maxCharges > 0)
                            ai.charges--;
                        TriggerCheatDeath(pawn, ai.Ext.cheatDeathKind, "超凡植入物「" + ai.def.label + "」");
                        return false;
                    }
                }
            }

            // 3. 背包内圣物免死（不灭神像、归乡圣石、衔尾蛇指环）
            if (pawn.inventory?.innerContainer != null)
            {
                foreach (Thing t in pawn.inventory.innerContainer.ToList())
                {
                    if (t == null || t.Destroyed)
                        continue;
                    MMTCollectibleExtension ext = t.def.GetModExtension<MMTCollectibleExtension>();
                    if (ext == null || ext.cheatDeathKind <= 0)
                        continue;
                    CompArchiteCharges charges = (t as ThingWithComps)?.GetComp<CompArchiteCharges>();
                    if (charges == null || !charges.CanAfford(1))
                        continue;
                    charges.TryConsume(1);
                    TriggerCheatDeath(pawn, ext.cheatDeathKind, "圣物「" + t.Label + "」");
                    charges.FlushPendingDestroy();
                    return false;
                }
            }
            return true;
        }

        public static void TriggerCheatDeath(Pawn pawn, int kind, string sourceName)
        {
            bool fullRestore = kind == 3;
            RestoreHealth(pawn, fullRestore);

            if (pawn.Spawned && pawn.Map != null)
                TeleportFx.Play(pawn.Position, pawn.Map);

            if (kind == 2)
            {
                Map home = ArchiteTeleportUtility.FindHomeMap(pawn.Map);
                if (home != null)
                    ArchiteTeleportUtility.TeleportPawns(new List<Pawn> { pawn }, home, home.Center);
            }

            Messages.Message($"{pawn.LabelShort} 触发{sourceName}，免除了一次致命伤害！", pawn, MessageTypeDefOf.PositiveEvent, false);
            if (pawn.Faction != null && pawn.Faction.IsPlayer)
            {
                Find.LetterStack.ReceiveLetter("超凡免死触发",
                    pawn.LabelShort + " 遭遇致命一击，被「" + sourceName + "」救回" + (kind == 2 ? "并立即传送回了主基地" : "并恢复了生命体征") + "。",
                    LetterDefOf.PositiveEvent, new LookTargets(pawn));
            }
        }

        public static void RestoreHealth(Pawn pawn, bool fullRestore)
        {
            if (pawn?.health == null)
                return;
            float healFraction = fullRestore ? 1f : 0.5f;
            List<Hediff> snapshot = new List<Hediff>(pawn.health.hediffSet.hediffs);
            foreach (Hediff h in snapshot)
            {
                if (h == null || h.def == null)
                    continue;
                if (h.def == HediffDefOf.BloodLoss)
                {
                    h.Severity = Mathf.Max(0f, h.Severity * (1f - healFraction));
                    if (h.Severity < 0.02f)
                        pawn.health.RemoveHediff(h);
                }
                else if (h is Hediff_Injury injury)
                {
                    injury.Severity = Mathf.Max(0f, injury.Severity * (1f - healFraction));
                }
            }
        }
    }

    /// <summary>灵盾伤害吸收（排在护盾类补丁之后、原版承伤之前）。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    [HarmonyPriority(300)]
    public static class CollectibleShieldAbsorbPatch
    {
        public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            if (__instance == null || __instance.Dead || __instance.Faction == null || !__instance.Faction.IsPlayer)
                return true;
            if (dinfo.Amount <= 0f || dinfo.Def == DamageDefOf.EMP)
                return true;
            if (__instance.genes?.GenesListForReading != null)
            {
                foreach (Gene gene in __instance.genes.GenesListForReading)
                {
                    if (gene is ArchiteGene ag && ag.Ext != null && ag.Ext.shieldMax > 0f && ag.shieldCur > 0.01f)
                    {
                        float absorb = Mathf.Min(ag.shieldCur, dinfo.Amount);
                        ag.shieldCur -= absorb;
                        float remain = dinfo.Amount - absorb;
                        if (remain <= 0.01f)
                        {
                            absorbed = true;
                            return false;
                        }
                        dinfo.SetAmount(remain);
                    }
                }
            }
            return true;
        }
    }

    /// <summary>棱镜反伤与相位闪烁受击被动（反伤带线程内递归锁，防双方互弹死循环）。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    public static class CollectiblePostDamagePatch
    {
        [ThreadStatic]
        private static bool inReflect;

        public static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            if (__instance == null || __instance.Dead || __instance.Faction == null || !__instance.Faction.IsPlayer)
                return;
            if (__instance.health?.hediffSet == null)
                return;

            foreach (Hediff h in __instance.health.hediffSet.hediffs)
            {
                if (!(h is Hediff_ArchiteImplant ai) || ai.Ext == null)
                    continue;
                if (!inReflect && totalDamageDealt > 0f && ai.Ext.reflectFraction > 0f
                    && dinfo.Instigator is Pawn attacker && attacker != __instance && !attacker.Dead)
                {
                    float reflectDamage = Mathf.Min(totalDamageDealt * ai.Ext.reflectFraction, 120f);
                    inReflect = true;
                    try
                    {
                        attacker.TakeDamage(new DamageInfo(dinfo.Def ?? DamageDefOf.Blunt, reflectDamage, 0.2f, -1f, __instance));
                    }
                    finally
                    {
                        inReflect = false;
                    }
                }

                if (ai.Ext.blinkOnHitRadius > 0 && totalDamageDealt > 0f && __instance.Spawned && __instance.Map != null
                    && Find.TickManager.TicksGame >= ai.nextBlinkTick && Rand.Chance(ai.Ext.blinkOnHitChance))
                {
                    ai.nextBlinkTick = Find.TickManager.TicksGame + Mathf.Max(600, ai.Ext.blinkOnHitCooldownTicks);
                    ArchiteEffectRunner.ExecuteEffect(new ArchiteEffectSpec
                    {
                        kind = ArchiteEffectKind.BlinkRandom,
                        radius = ai.Ext.blinkOnHitRadius
                    }, __instance, null);
                }
            }
        }
    }
}
