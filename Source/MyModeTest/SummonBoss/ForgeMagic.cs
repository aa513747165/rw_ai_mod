using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // ========== 锻造 forge 框架（召唤兽 Boss · Ordrahm，移植自 RimWorld: Summons 的
    // Thorns/ForgeBlessing/AnvilWard/BladeStorm） ==========
    // Ordrahm 是锤钢锻打的巨龙，胸中燃着锻炉，背上铸着百兵。
    // 战斗被动（ThornsExtension）：近战攻击它的敌人被反切——固定 6 + 承受伤害 35%（Cut/AP0.3，
    // 仅 2.5 格内近战，远程/爆炸不反；双方都有反伤扩展时不互弹防递归）。
    // 技能：ForgeBlessing 武器祝福（单体友军 40s：近战×1.5/远程 CD×0.7/命中+4/射击精度+4，
    // CD 300）、AnvilWard 钢甲新星（自身 r9 友军 60s：护甲 +0.4利/+0.3钝/+0.3热，CD 1200）、
    // BladeStorm 刃风暴（Ecstasy：目标点 r12，4.8s 锁定 → 7.6s/9.8s 双波各 2×26 Stab/AP0.5
    // + 眩晕 210tick，盘旋刀刃用原版近战武器贴图绘制，与原作 Forge.DrawBlade 同思路）。
    // 友方技能 AI 无法瞄准，Boss 侧由种族 comp CompMMTForgeKeeper 自动施放（战斗状态下
    // 每 300tick 刷新圈内友军祝福、每 1200tick 钢甲新星）；玩家侧同名技能手动施放（Dev 授予）。

    /// <summary> 反伤扩展（对照原作 ThornsExtension）：挂在种族 ThingDef 上。 </summary>
    public class DefModExtension_MMTThorns : DefModExtension
    {
        /// <summary>固定反伤（原作 6）。</summary>
        public float flat = 6f;
        /// <summary>承受伤害反弹比例（原作 0.35）。</summary>
        public float share = 0.35f;
    }

    /// <summary>反伤补丁（对照原作 Patch_Thing_TakeDamage_Thorns）：仅近战（非远程/非爆炸）
    /// 且攻击者在 2.5 格内时反弹 Cut；攻击方也带反伤扩展时不反弹，避免双反伤互弹死循环。</summary>
    [HarmonyPatch(typeof(Thing), "TakeDamage")]
    public static class Patch_Thing_TakeDamage_MMTThorns
    {
        public static void Postfix(Thing __instance, DamageInfo dinfo, DamageWorker.DamageResult __result)
        {
            if (!(__instance is Pawn victim) || __result == null || __result.totalDamageDealt <= 0f
                || dinfo.Def == null || dinfo.Def.isRanged || dinfo.Def.isExplosive)
            {
                return;
            }
            DefModExtension_MMTThorns thorns = victim.def.GetModExtension<DefModExtension_MMTThorns>();
            if (thorns == null)
            {
                return;
            }
            if (!(dinfo.Instigator is Pawn attacker) || attacker == victim || attacker.Dead || !attacker.Spawned)
            {
                return;
            }
            if (attacker.def.GetModExtension<DefModExtension_MMTThorns>() != null)
            {
                return;
            }
            if (!attacker.Position.InHorDistOf(victim.Position, 2.5f))
            {
                return;
            }
            float amount = thorns.flat + thorns.share * __result.totalDamageDealt;
            attacker.TakeDamage(new DamageInfo(DamageDefOf.Cut, amount, 0.3f, -1f, victim));
            if (attacker.Spawned)
            {
                FleckMaker.ThrowMicroSparks(attacker.DrawPos, attacker.Map);
            }
        }
    }

    /// <summary> 锻造工具：祝福施加/刷新。 </summary>
    public static class MMTForgeUtil
    {
        /// <summary>给目标上祝福 hediff（已有则移除重上=刷新时长），橙色火花反馈。</summary>
        public static void Bless(Thing caster, Pawn target, string hediffDefName)
        {
            if (target == null || target.Dead || target.health == null)
            {
                return;
            }
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(hediffDefName);
            if (def == null)
            {
                return;
            }
            Hediff old = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (old != null)
            {
                target.health.RemoveHediff(old);
            }
            target.health.AddHediff(def);
            if (target.Spawned)
            {
                FleckMaker.ThrowMicroSparks(target.DrawPos, target.Map);
                FleckMaker.ThrowMetaIcon(target.Position, target.Map, DefDatabase<FleckDef>.GetNamedSilentFail("MMT_Fleck_BuffSpark") ?? FleckDefOf.HealingCross);
            }
        }
    }

    // ========== Boss 侧自动施放 comp（战斗状态下自动武装友军） ==========

    public class CompProperties_MMTForgeKeeper : CompProperties
    {
        /// <summary>武器祝福：间隔 tick（原作 300）、范围（原作 14）。</summary>
        public int blessIntervalTicks = 300;
        public float blessRange = 14f;
        /// <summary>钢甲新星：间隔 tick（原作 1200）、半径（原作 9）。</summary>
        public int wardIntervalTicks = 1200;
        public float wardRadius = 9f;

        public CompProperties_MMTForgeKeeper()
        {
            compClass = typeof(CompMMTForgeKeeper);
        }
    }

    /// <summary>锻造龙自动施放：战斗中周期性给圈内同派系友军（含自身）刷新祝福与钢甲。</summary>
    public class CompMMTForgeKeeper : ThingComp
    {
        private int blessCd = 120;
        private int wardCd = 600;
        private int hostileCheckCd;
        private bool cachedHostiles;

        public CompProperties_MMTForgeKeeper Props => (CompProperties_MMTForgeKeeper)props;

        private Pawn Pawn => parent as Pawn;

        public override void CompTick()
        {
            base.CompTick();
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Downed)
            {
                return;
            }
            // 战斗门槛改为"图上存在敌对 pawn"（60tick 缓存）：裸生成无 lord 时
            // mindState.enemyTarget 恒 null，旧判定会让祝福/钢甲永远停摆。
            if (hostileCheckCd-- <= 0)
            {
                hostileCheckCd = 60;
                cachedHostiles = pawn.Map.mapPawns.AllPawnsSpawned.Any(p => !p.Dead && p.HostileTo(pawn));
            }
            if (!cachedHostiles)
            {
                return;
            }
            if (blessCd > 0) blessCd--;
            if (wardCd > 0) wardCd--;
            if (blessCd <= 0)
            {
                foreach (Pawn p in MMTGroveUtil.FriendsAround(pawn, pawn.DrawPos, Props.blessRange))
                {
                    MMTForgeUtil.Bless(pawn, p, "MMT_SummonForged");
                }
                blessCd = Props.blessIntervalTicks;
            }
            if (wardCd <= 0)
            {
                List<Pawn> warded = MMTGroveUtil.FriendsAround(pawn, pawn.DrawPos, Props.wardRadius);
                foreach (Pawn p in warded)
                {
                    MMTForgeUtil.Bless(pawn, p, "MMT_SummonIronclad");
                }
                if (warded.Count > 0 && pawn.Map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(0.5f);
                }
                wardCd = Props.wardIntervalTicks;
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref blessCd, "blessCd", 120);
            Scribe_Values.Look(ref wardCd, "wardCd", 600);
        }
    }

    // ========== 玩家技能出口：武器祝福（单体友军） ==========

    public class CompProperties_MMTForgeBlessing : CompProperties_AbilityEffect
    {
        public CompProperties_MMTForgeBlessing()
        {
            compClass = typeof(CompAbilityEffect_MMTForgeBlessing);
        }
    }

    /// <summary>武器祝福：给一个友军 pawn 上「锻造祝福」（近战×1.5/远程 CD×0.7/命中+4）。</summary>
    public class CompAbilityEffect_MMTForgeBlessing : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (target.Thing is Pawn pawn)
            {
                MMTForgeUtil.Bless(parent.pawn, pawn, "MMT_SummonForged");
            }
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            return target.Thing is Pawn pawn && !pawn.Dead && base.Valid(target, throwMessages);
        }
    }

    // ========== 玩家技能出口：钢甲新星（自身 r9 友军护甲） ==========

    public class CompProperties_MMTAnvilWard : CompProperties_MMTAoETargetBase
    {
        public CompProperties_MMTAnvilWard()
        {
            compClass = typeof(CompAbilityEffect_MMTAnvilWard);
            radius = 9f;
            targetFriendly = true;
        }
    }

    /// <summary>钢甲新星：自身周围友军（含自身）上「钢甲护体」（护甲 +0.4利/+0.3钝/+0.3热）。</summary>
    public class CompAbilityEffect_MMTAnvilWard : CompAbilityEffect_MMTAoETargetBase
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            // 效果恒以自身为圆心（原作 AnvilWard 无目标点，原地放新星）
            List<Pawn> warded = MMTGroveUtil.FriendsAround(caster, caster.DrawPos, Props.radius);
            foreach (Pawn p in warded)
            {
                MMTForgeUtil.Bless(caster, p, "MMT_SummonIronclad");
            }
            if (map == Find.CurrentMap)
            {
                Find.CameraDriver.shaker.DoShake(0.5f);
            }
        }
    }

    // ========== Ecstasy · 刃风暴（BladeStorm：盘旋刀刃双波斩击） ==========

    public class CompProperties_MMTBladeStorm : CompProperties_MMTAoETargetBase
    {
        /// <summary>锁定目标时点秒（原作 Aim 5.2，快照取 4.8s 与原作 JobDriver 一致）。</summary>
        public float aimSeconds = 4.8f;
        /// <summary>两波斩击时点秒（原作 FirstVolley 7.6 / SecondVolley 9.8）。</summary>
        public float firstVolleySeconds = 7.6f;
        public float secondVolleySeconds = 9.8f;
        /// <summary>收场时点秒（原作 Shatter 11.6 后留 0.4s 余韵）。</summary>
        public float endSeconds = 12f;
        /// <summary>盘旋刀刃数（视觉，原作 Blades 36 为全程总数，MMT 常驻盘旋取 12）。</summary>
        public int bladeCount = 12;
        /// <summary>每波每目标斩击次数/单发伤害/穿甲（原作 2×26 Stab/AP0.5）。</summary>
        public int volleyHits = 2;
        public float volleyDamage = 26f;
        public float volleyPenetration = 0.5f;
        /// <summary>眩晕 tick（原作 210）。</summary>
        public int stunTicks = 210;

        public CompProperties_MMTBladeStorm()
        {
            compClass = typeof(CompAbilityEffect_MMTBladeStorm);
            radius = 12f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTBladeStorm : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTBladeStorm Props => (CompProperties_MMTBladeStorm)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_BladeStorm");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_BladeStorm 定义，无法施放刃风暴");
                return;
            }
            Thing_MMTBladeStorm storm = (Thing_MMTBladeStorm)GenSpawn.Spawn(def, target.Cell, map);
            storm.Setup(caster, Props);
        }
    }

    /// <summary>刃风暴实体：原版近战武器贴图化作盘旋刀刃（原作 Forge.DrawBlade 同思路），
    /// 4.8s 收拢锁定 → 7.6s/9.8s 双波斩击圈内敌人 → 12s 散场。读档即销毁（纯演出实体）。</summary>
    public class Thing_MMTBladeStorm : Thing
    {
        /// <summary>原作 Forge.Weapons 同款十把原版近战武器（刀刃视觉）。</summary>
        private static readonly string[] WeaponDefNames =
        {
            "MeleeWeapon_LongSword", "MeleeWeapon_Axe", "MeleeWeapon_Spear", "MeleeWeapon_Knife",
            "MeleeWeapon_Gladius", "MeleeWeapon_Mace", "MeleeWeapon_Club", "MeleeWeapon_Zeushammer",
            "MeleeWeapon_PlasmaSword", "MeleeWeapon_Ikwa"
        };

        private Thing caster;
        private float radius = 12f;
        private int aimTick = 288;
        private int firstVolleyTick = 456;
        private int secondVolleyTick = 588;
        private int endTick = 720;
        private int bladeCount = 12;
        private int volleyHits = 2;
        private float volleyDamage = 26f;
        private float volleyPenetration = 0.5f;
        private int stunTicks = 210;
        private int age;
        private int volleys;
        private List<Pawn> targets;
        private Material[] bladeMats;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTBladeStorm p)
        {
            this.caster = caster;
            radius = p.radius;
            aimTick = p.aimSeconds.SecondsToTicks();
            firstVolleyTick = p.firstVolleySeconds.SecondsToTicks();
            secondVolleyTick = p.secondVolleySeconds.SecondsToTicks();
            endTick = p.endSeconds.SecondsToTicks();
            bladeCount = Mathf.Max(1, p.bladeCount);
            volleyHits = Mathf.Max(1, p.volleyHits);
            volleyDamage = p.volleyDamage;
            volleyPenetration = p.volleyPenetration;
            stunTicks = p.stunTicks;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
            if (!respawningAfterLoad)
            {
                List<Material> mats = new List<Material>();
                foreach (string defName in WeaponDefNames)
                {
                    ThingDef weapon = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                    if (weapon?.graphic?.MatSingle != null)
                    {
                        mats.Add(weapon.graphic.MatSingle);
                    }
                }
                bladeMats = mats.ToArray();
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || Map == null)
            {
                Destroy();
                return;
            }
            age++;
            // 锁定：快照圈内敌对 pawn
            if (targets == null && age >= aimTick)
            {
                targets = new List<Pawn>();
                foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
                {
                    if (!p.Dead && (caster == null || p.HostileTo(caster))
                        && (p.DrawPos - DrawPos).MagnitudeHorizontal() <= radius)
                    {
                        targets.Add(p);
                    }
                }
                targets.SortBy(t => t.thingIDNumber);
            }
            // 双波斩击
            if ((volleys == 0 && age >= firstVolleyTick) || (volleys == 1 && age >= secondVolleyTick))
            {
                volleys++;
                int struck = 0;
                if (targets != null)
                {
                    foreach (Pawn p in targets.Where(t => t.Spawned && !t.Dead))
                    {
                        for (int i = 0; i < volleyHits; i++)
                        {
                            p.TakeDamage(new DamageInfo(DamageDefOf.Stab, volleyDamage, volleyPenetration, -1f, caster));
                        }
                        if (!p.Dead)
                        {
                            p.stances?.stunner?.StunFor(stunTicks, caster, false, false, false);
                        }
                        FleckMaker.ThrowMicroSparks(p.DrawPos, Map);
                        struck++;
                    }
                }
                if (struck > 0 && Map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(0.4f);
                }
            }
            if (age >= endTick)
            {
                Destroy();
            }
        }

        /// <summary>自绘：刀刃环绕目标点盘旋——锁定期收拢，斩击波后外扩闪散再合拢。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (bladeMats == null || bladeMats.Length == 0 || Map != Find.CurrentMap)
            {
                return;
            }
            // 锁定期红色预警圈
            if (age < aimTick)
            {
                Color warn = new Color(1f, 0.45f, 0.2f, 0.4f);
                MMTDelayedStrikeUtil.DrawWarningCircle(Position, radius, warn, age);
            }
            // 盘旋半径：收拢 10→3（0~aim），斩击瞬间外扩至 9 后回落 3
            float orbit;
            if (age < aimTick)
            {
                orbit = Mathf.Lerp(10f, 3f, MMTSweepBeamUtil.Smooth01(age / (float)aimTick));
            }
            else
            {
                int sinceVolley = age - (volleys == 0 ? aimTick : volleys == 1 ? firstVolleyTick : secondVolleyTick);
                orbit = 3f + 6f * Mathf.Exp(-sinceVolley / 8f);
            }
            // 斩击波后短暂提亮，散场前淡出
            float alpha = Mathf.Clamp01((endTick - age) / 45f);
            Vector3 center = Position.ToVector3Shifted();
            center.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            float spin = age * 4.5f;
            for (int i = 0; i < bladeCount; i++)
            {
                float ang = spin + i * (360f / bladeCount);
                Vector3 offset = Quaternion.Euler(0f, ang, 0f) * new Vector3(orbit, 0f, 0f);
                Vector3 pos = center + offset;
                // 刀刃沿轨道切线方向立起旋转（水平 quad 上画平面旋转，俯视可见）
                Quaternion rot = Quaternion.AngleAxis(ang + 90f + age * 12f, Vector3.up);
                Material mat = bladeMats[i % bladeMats.Length];
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(pos, rot, new Vector3(1.6f, 1f, 1.6f) * alpha), mat, 0);
            }
        }
    }
}
