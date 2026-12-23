using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>精英护盾 HediffComp 参数（mmt-elite-support-design.md，数值唯一权威在 XML）。</summary>
    public class HediffCompProperties_MMTShield : HediffCompProperties
    {
        /// <summary>护盾值上限。</summary>
        public float maxShield = 150f;
        /// <summary>最后一次受击后多少 tick 才开始回充。</summary>
        public int regenDelayTicks = 480;
        /// <summary>回充速率（护盾值/秒）；0 = 不回充（群体临时护盾）。</summary>
        public float regenPerSecond;
        /// <summary>护盾被打空后的瘫痪期 tick（期间不回充）。</summary>
        public int breakDownticks = 360;
        /// <summary>受击护盾环 mote 的 ThingDef defName（空=不放 mote）。</summary>
        public string shieldMoteDefName = "MMT_Mote_EliteShieldRing";
        /// <summary>护盾环 mote 缩放（格）。</summary>
        public float shieldMoteScale = 2f;
        /// <summary>护盾环染色。</summary>
        public Color shieldMoteTint = new Color(0.4f, 0.8f, 1f, 0.8f);

        public HediffCompProperties_MMTShield()
        {
            compClass = typeof(HediffComp_MMTShield);
        }
    }

    /// <summary>
    /// 精英护盾 HediffComp：吸收/破碎瘫痪/延迟回充逻辑复刻 CompMMTBossShield（BossShield.cs），
    /// 改由 Hediff 承载——个人护盾（盾牌兵常驻）与群体护盾（限时 TimedExpire）共用。
    /// 伤害吸收由 MMT_EliteShieldAbsorbPatch（PreApplyDamage 前置）驱动。
    /// </summary>
    public class HediffComp_MMTShield : HediffComp
    {
        private float shieldEnergy = -1f;
        private int lastDamageTick = -99999;
        private int breakStartTick = -1;

        public HediffCompProperties_MMTShield Props => (HediffCompProperties_MMTShield)props;

        public float ShieldEnergy => shieldEnergy;

        public bool Broken => breakStartTick >= 0;

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            shieldEnergy = Props.maxShield;
        }

        /// <summary>尝试用护盾吸收本次伤害；返回 true=完全吸收（调用方置 absorbed 并跳过原方法）。</summary>
        public bool TryAbsorb(ref DamageInfo dinfo)
        {
            if (Broken || shieldEnergy <= 0f) return false;
            lastDamageTick = Find.TickManager.TicksGame;
            shieldEnergy -= dinfo.Amount;
            SpawnShieldMote();
            PlaySound("EnergyShield_AbsorbDamage");
            if (shieldEnergy <= 0f)
            {
                shieldEnergy = 0f;
                breakStartTick = Find.TickManager.TicksGame;
                PlaySound("EnergyShield_Broken");
                if (parent.pawn?.Map != null)
                    FleckMaker.Static(parent.pawn.TrueCenter(), parent.pawn.Map, FleckDefOf.ExplosionFlash, 3f);
            }
            return true;
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (parent.pawn == null || !parent.pawn.Spawned) return;
            int now = Find.TickManager.TicksGame;
            // 瘫痪期：倒计时结束后解除（护盾清零待回充）
            if (Broken)
            {
                if (now - breakStartTick >= Props.breakDownticks)
                {
                    breakStartTick = -1;
                    lastDamageTick = now;
                    // 不回充的临时护盾：破碎且瘫痪期结束即摘除（限时过期由 TimedExpire 兜底）
                    if (Props.regenPerSecond <= 0f && parent.pawn != null)
                        parent.pawn.health.RemoveHediff(parent);
                }
                return;
            }
            if (Props.regenPerSecond <= 0f || shieldEnergy >= Props.maxShield) return;
            if (now - lastDamageTick < Props.regenDelayTicks) return;
            shieldEnergy += Props.regenPerSecond / 60f;
            if (shieldEnergy >= Props.maxShield)
            {
                shieldEnergy = Props.maxShield;
                PlaySound("EnergyShield_Reset");
            }
        }

        private void SpawnShieldMote()
        {
            Pawn pawn = parent.pawn;
            if (pawn?.Map == null || Props.shieldMoteDefName.NullOrEmpty()) return;
            ThingDef moteDef = DefDatabase<ThingDef>.GetNamedSilentFail(Props.shieldMoteDefName);
            if (moteDef == null) return;
            Mote mote = MoteMaker.MakeStaticMote(pawn.TrueCenter(), pawn.Map, moteDef, Props.shieldMoteScale);
            if (mote != null) mote.instanceColor = Props.shieldMoteTint;
        }

        private void PlaySound(string defName)
        {
            Pawn pawn = parent.pawn;
            if (pawn?.Map == null) return;
            SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail(defName);
            if (sound != null)
                SoundStarter.PlayOneShot(sound, new TargetInfo(pawn.Position, pawn.Map));
        }

        public override string CompTipStringExtra
        {
            get
            {
                if (Broken) return "精英护盾：已破碎";
                return "精英护盾：" + shieldEnergy.ToString("F0") + " / " + Props.maxShield.ToString("F0");
            }
        }

        public override void CompExposeData()
        {
            Scribe_Values.Look(ref shieldEnergy, "mmtEliteShieldEnergy", -1f);
            Scribe_Values.Look(ref lastDamageTick, "mmtEliteShieldLastDamageTick", -99999);
            Scribe_Values.Look(ref breakStartTick, "mmtEliteShieldBreakStartTick", -1);
        }
    }

    /// <summary>
    /// 精英护盾伤害吸收补丁：PreApplyDamage 前置，身上第一个有余量的 MMTShield 全额吸收。
    /// 与 Boss 护盾补丁（MMT_BossShieldAbsorbPatch）、装备吸收补丁并存：
    /// Boss 补丁先命中则跳过原方法，本补丁不会执行；互不冲突。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), "PreApplyDamage")]
    public static class MMT_EliteShieldAbsorbPatch
    {
        public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            if (__instance?.health?.hediffSet == null) return true;
            List<Hediff> hediffs = __instance.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is HediffWithComps hwc) || hwc.comps == null)
                    continue;
                for (int j = 0; j < hwc.comps.Count; j++)
                {
                    if (hwc.comps[j] is HediffComp_MMTShield shield && shield.TryAbsorb(ref dinfo))
                    {
                        absorbed = true;
                        return false;
                    }
                }
            }
            return true;
        }
    }

    /// <summary>自爆兵死亡触发参数（半伤补爆）。</summary>
    public class HediffCompProperties_Kamikaze : HediffCompProperties
    {
        /// <summary>计时引爆物 ThingDef。</summary>
        public string timerDefName = "MMT_DetonationTimer";
        /// <summary>死亡引爆伤害系数（相对主动引爆）。</summary>
        public float deathDamageFactor = 0.5f;
        /// <summary>主动引爆基准伤害/穿甲/半径（死亡引爆按系数折算伤害）。</summary>
        public float damage = 55f;
        public float armorPenetration = 0.3f;
        public float radius = 3.5f;
        public string damageDefName = "Bomb";

        public HediffCompProperties_Kamikaze()
        {
            compClass = typeof(HediffComp_Kamikaze);
        }
    }

    /// <summary>
    /// 自爆兵死亡触发（mmt-elite-support-design.md）：被打死时立即半伤引爆
    /// （无警示圈，鼓励提前击毙）；主动引爆走技能 MMT_EliteSupport_Detonate
    /// （CompAbilityEffect_MMTSelfDestruct 会摘除本 Hediff 再击杀，不会双爆）。
    /// </summary>
    public class HediffComp_Kamikaze : HediffComp
    {
        public HediffCompProperties_Kamikaze Props => (HediffCompProperties_Kamikaze)props;

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Pawn pawn = parent.pawn;
            if (pawn?.Map == null || !pawn.PositionHeld.IsValid) return;
            ThingDef timerDef = DefDatabase<ThingDef>.GetNamedSilentFail(Props.timerDefName);
            if (timerDef == null) return;
            // 无警示：0 tick 延迟下一 tick 即爆，伤害减半
            Thing_MMTDetonationTimer timer = (Thing_MMTDetonationTimer)GenSpawn.Spawn(
                timerDef, pawn.PositionHeld, pawn.Map);
            timer.Setup(Props.damage * Props.deathDamageFactor, Props.armorPenetration, Props.radius,
                0, pawn.Faction, null, Props.damageDefName);
        }
    }
}
