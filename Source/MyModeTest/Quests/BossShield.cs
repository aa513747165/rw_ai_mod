using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>
    /// Boss 能量护盾（钢铁环垒 P3 核心）：独立护盾值吸收全部伤害，被打空后破碎进入瘫痪期，
    /// 瘫痪结束且距上次受击超过延迟后按速率回充。
    /// 生效门禁：宿主当前 GCF rig 的 defName == activeRigDefName（反射读 CompGiantRig.RigDef，
    /// 对 GCF 零编译期依赖；引用本 comp 的 ThingDef 在 GCFBoss 条件文件夹，GCF 缺席时本 comp
    /// 不会出现在任何 pawn 身上，反射查找自然落空）。
    /// 全部数值/视觉/音效走 XML 字段，C# 只保留兜底默认值。
    /// </summary>
    public class CompProperties_MMTBossShield : CompProperties
    {
        /// <summary>护盾值上限。</summary>
        public float maxShield = 600f;
        /// <summary>最后一次受击后多少 tick 才开始回充。</summary>
        public int regenDelayTicks = 600;
        /// <summary>回充速率（护盾值/秒）。</summary>
        public float regenPerSecond = 60f;
        /// <summary>护盾被打空后的瘫痪期 tick（期间不回充）。</summary>
        public int breakDownticks = 900;
        /// <summary>仅当宿主当前 rig 为该 defName 时护盾生效（空=恒生效）。</summary>
        public string activeRigDefName;
        /// <summary>受击护盾环 mote 的 ThingDef defName（空=不放 mote）。</summary>
        public string shieldMoteDefName = "MMT_Mote_FortressShieldRing";
        /// <summary>护盾环 mote 贴图（仅作校验/文档用，mote Def 自带贴图）。</summary>
        public string shieldTexPath = "Things/Mote/MMT_FortressShieldRing";
        /// <summary>护盾环 mote 缩放（格）。</summary>
        public float shieldMoteScale = 4.5f;
        /// <summary>护盾激活期间脉动重放光环的间隔（tick，&lt;=0 不常驻显示；
        /// mote 淡出 0.45s=27t，30t 一播读作常驻护盾罩）。</summary>
        public int ringPulseIntervalTicks = 30;
        /// <summary>吸收音效（空=原版 EnergyShield_AbsorbDamage）。</summary>
        public string absorbSoundDefName;
        /// <summary>破碎音效（空=原版 EnergyShield_Broken）。</summary>
        public string breakSoundDefName;
        /// <summary>回充完成音效（空=原版 EnergyShield_Reset）。</summary>
        public string regenSoundDefName;

        public CompProperties_MMTBossShield()
        {
            compClass = typeof(CompMMTBossShield);
        }
    }

    public class CompMMTBossShield : ThingComp
    {
        private float shieldEnergy;
        private int lastDamageTick = -99999;
        private int breakStartTick = -1;

        private static PropertyInfo rigDefProp;
        private static bool rigDefPropSearched;

        public CompProperties_MMTBossShield Props => (CompProperties_MMTBossShield)props;

        public float ShieldEnergy => shieldEnergy;
        public bool Broken => breakStartTick >= 0;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                shieldEnergy = Props.maxShield;
            }
        }

        /// <summary>护盾当前是否生效（rig 门禁 + 非瘫痪）。</summary>
        public bool ShieldActive
        {
            get
            {
                if (Broken)
                {
                    return false;
                }
                string rigGate = Props.activeRigDefName;
                if (rigGate.NullOrEmpty())
                {
                    return true;
                }
                return CurrentRigDefName() == rigGate;
            }
        }

        /// <summary>反射读宿主 GCF CompGiantRig 的当前 RigDef 名（GCF 缺席/无该 comp 返回 null）。</summary>
        private string CurrentRigDefName()
        {
            Pawn pawn = parent as Pawn;
            if (pawn == null)
            {
                return null;
            }
            if (!rigDefPropSearched)
            {
                rigDefPropSearched = true;
                Type t = GenTypes.GetTypeInAnyAssembly("GiantCreatureFramework.CompGiantRig");
                if (t != null)
                {
                    rigDefProp = t.GetProperty("RigDef", BindingFlags.Public | BindingFlags.Instance);
                }
            }
            if (rigDefProp == null)
            {
                return null;
            }
            for (int i = 0; i < pawn.AllComps.Count; i++)
            {
                ThingComp c = pawn.AllComps[i];
                if (c.GetType() == rigDefProp.DeclaringType)
                {
                    Def rig = rigDefProp.GetValue(c, null) as Def;
                    return rig != null ? rig.defName : null;
                }
            }
            return null;
        }

        /// <summary>尝试用护盾吸收本次伤害；返回 true=完全吸收（调用方应置 absorbed 并跳过原方法）。</summary>
        public bool TryAbsorb(Pawn pawn, ref DamageInfo dinfo)
        {
            if (!ShieldActive || shieldEnergy <= 0f)
            {
                return false;
            }
            lastDamageTick = Find.TickManager.TicksGame;
            shieldEnergy -= dinfo.Amount;
            SpawnShieldMote(pawn);
            PlaySound(Props.absorbSoundDefName, "EnergyShield_AbsorbDamage", pawn);
            if (shieldEnergy <= 0f)
            {
                shieldEnergy = 0f;
                breakStartTick = Find.TickManager.TicksGame;
                PlaySound(Props.breakSoundDefName, "EnergyShield_Broken", pawn);
                FleckMaker.Static(pawn.TrueCenter(), pawn.Map, FleckDefOf.ExplosionFlash, 6f);
            }
            return true;
        }

        private void SpawnShieldMote(Pawn pawn)
        {
            if (pawn.Map == null || Props.shieldMoteDefName.NullOrEmpty())
            {
                return;
            }
            ThingDef moteDef = DefDatabase<ThingDef>.GetNamedSilentFail(Props.shieldMoteDefName);
            if (moteDef != null)
            {
                MoteMaker.MakeStaticMote(pawn.TrueCenter(), pawn.Map, moteDef, Props.shieldMoteScale);
            }
        }

        private void PlaySound(string defName, string fallbackDefName, Pawn pawn)
        {
            if (pawn.Map == null)
            {
                return;
            }
            SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail(
                defName.NullOrEmpty() ? fallbackDefName : defName);
            if (sound != null)
            {
                SoundStarter.PlayOneShot(sound, new TargetInfo(pawn.Position, pawn.Map));
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            Pawn pawn = parent as Pawn;
            if (pawn == null || !pawn.Spawned)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            // 瘫痪期：倒计时结束后护盾清零待回充
            if (Broken)
            {
                if (now - breakStartTick >= Props.breakDownticks)
                {
                    breakStartTick = -1;
                    lastDamageTick = now;
                }
                return;
            }
            if (!ShieldActive)
            {
                return;
            }
            // 常驻护盾罩：激活期间脉动重放光环（mote 淡出 ~27t，间隔 30t 近似连续）
            if (Props.ringPulseIntervalTicks > 0 && now % Props.ringPulseIntervalTicks == 0)
            {
                SpawnShieldMote(pawn);
            }
            if (shieldEnergy >= Props.maxShield)
            {
                return;
            }
            if (now - lastDamageTick < Props.regenDelayTicks)
            {
                return;
            }
            shieldEnergy += Props.regenPerSecond / 60f;
            if (shieldEnergy >= Props.maxShield)
            {
                shieldEnergy = Props.maxShield;
                PlaySound(Props.regenSoundDefName, "EnergyShield_Reset", pawn);
            }
        }

        /// <summary>查看面板显示护盾状态（仅生效阶段）。</summary>
        public override string CompInspectStringExtra()
        {
            if (!ShieldActive && !Broken)
            {
                return null;
            }
            if (Broken)
            {
                return "能量护盾：已破碎";
            }
            return "能量护盾：" + shieldEnergy.ToString("F0") + " / " + Props.maxShield.ToString("F0");
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref shieldEnergy, "mmtBossShieldEnergy", 0f);
            Scribe_Values.Look(ref lastDamageTick, "mmtBossShieldLastDamageTick", -99999);
            Scribe_Values.Look(ref breakStartTick, "mmtBossShieldBreakStartTick", -1);
        }
    }

    /// <summary>
    /// Boss 护盾伤害吸收补丁：PreApplyDamage 前置，护盾生效且有余量时全额吸收。
    /// 与装备吸收补丁（MMT_WornDamageAbsorbPatch）并存：Boss 无穿戴装备，互不冲突。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), "PreApplyDamage")]
    public static class MMT_BossShieldAbsorbPatch
    {
        public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            CompMMTBossShield shield = __instance.GetComp<CompMMTBossShield>();
            if (shield != null && shield.TryAbsorb(__instance, ref dinfo))
            {
                absorbed = true;
                return false;
            }
            return true;
        }
    }
}
