using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 天国审判（召唤兽 Boss · Isharu 大招，移植自 RimWorld: Summons 的 Judgment） ==========
    // 选定区域后先展开金色符咒法阵（预警圈 + 中央旋转放大的符咒贴图），法阵成型瞬间
    // 锁定圈内所有敌对 pawn，随后光矛以固定节奏（每 0.12 秒一支）逐一点名：
    // 每支光矛自目标以北"高空"压落（正交俯视下高度画成 +Z 北偏，同延时打击陨石），
    // 落地对锁定的 pawn 结算一次重击（原作 75 钝击 / 穿甲 1.0，无视其走位）。
    // 视觉参数全走 XML（CompProperties_MMTJudgmentSpears）；C# 只保留兜底默认。
    // 参数运行时传入不进存档，读档后首个 tick 自毁（法阵阶段）或立即结算兜底（光矛阶段）。

    /// <summary>天国审判技能 comp：确认落点后生成符咒法阵调度器（radius = 法阵半径/预览圈）。</summary>
    public class CompProperties_MMTJudgmentSpears : CompProperties_MMTAoETargetBase
    {
        /// <summary>符咒法阵展开时长秒（之后锁定目标开始点名）。</summary>
        public float sigilSeconds = 3f;
        /// <summary>光矛点名间隔 tick（原作 SpearAt 间隔 0.12s ≈ 7 tick）。</summary>
        public int strikeIntervalTicks = 7;
        /// <summary>每矛伤害（原作 75）与穿甲（原作 1.0）。</summary>
        public float damage = 75f;
        public float armorPenetration = 1f;
        /// <summary>伤害类型名（null = Blunt）。</summary>
        public string damageDefName;
        /// <summary>光矛坠落耗时 tick 与视觉高度（格，向北偏移）。</summary>
        public int spearFallTicks = 14;
        public float spearHeightCells = 7f;
        /// <summary>符咒贴图（法阵中央旋转放大）与染色。</summary>
        public string sigilTexPath = "Things/Pawn/Summons/Fx/IsharuTalisman";
        public Color sigilTint = new Color(1f, 0.85f, 0.45f);
        /// <summary>光矛贴图与染色。</summary>
        public string spearTexPath = "Things/Pawn/Summons/Fx/Streak";
        public Color spearTint = new Color(1f, 0.9f, 0.6f);
        /// <summary>光矛宽度（格）。</summary>
        public float spearWidth = 0.7f;
        /// <summary>预警圈染色。</summary>
        public Color warningTint = new Color(1f, 0.8f, 0.4f);
        /// <summary>光矛落地音效名（null = Explosion_Stun）。</summary>
        public string impactSoundDefName;

        public CompProperties_MMTJudgmentSpears()
        {
            compClass = typeof(CompAbilityEffect_MMTJudgmentSpears);
            radius = 12f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTJudgmentSpears : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTJudgmentSpears Props => (CompProperties_MMTJudgmentSpears)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_JudgmentSigil");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_JudgmentSigil 定义，无法发动天国审判");
                return;
            }
            Thing_MMTJudgmentSigil sigil = (Thing_MMTJudgmentSigil)GenSpawn.Spawn(def, target.Cell, map);
            sigil.Setup(caster, Props);
        }
    }

    /// <summary>
    /// 符咒法阵调度器：展开期自绘金色预警圈 + 中央旋转放大的符咒；
    /// 成型瞬间按 thingID 顺序锁定圈内敌对 pawn，随后按固定间隔逐一发射光矛，点完自毁。
    /// </summary>
    public class Thing_MMTJudgmentSigil : Thing
    {
        private Thing caster;
        private CompProperties_MMTJudgmentSpears sigilProps;
        private int age = -1;
        private int sigilTicks;
        private List<Pawn> targets;
        private int struck;
        private int ticksUntilNext;
        private Material sigilMat;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTJudgmentSpears p)
        {
            this.caster = caster;
            sigilProps = p;
            sigilTicks = Mathf.Max(1, p.sigilSeconds.SecondsToTicks());
            age = 0;
            if (!p.sigilTexPath.NullOrEmpty())
            {
                sigilMat = MaterialPool.MatFrom(p.sigilTexPath, ShaderDatabase.MoteGlow, p.sigilTint);
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || sigilProps == null || Map == null)
            {
                Destroy();
                return;
            }
            age++;
            if (age < sigilTicks)
            {
                return;
            }
            if (targets == null)
            {
                SealTargets();
            }
            if (--ticksUntilNext > 0)
            {
                return;
            }
            ticksUntilNext = Mathf.Max(1, sigilProps.strikeIntervalTicks);
            while (struck < targets.Count)
            {
                Pawn target = targets[struck++];
                if (target != null && target.Spawned && !target.Dead)
                {
                    LaunchSpear(target);
                    return;
                }
            }
            // 全部点完：留片刻让最后一矛落地后自毁
            if (age > sigilTicks + sigilProps.spearFallTicks + 30)
            {
                Destroy();
            }
        }

        /// <summary>法阵成型：锁定圈内所有敌对 pawn（按 thingID 排序，点名顺序稳定）。</summary>
        private void SealTargets()
        {
            Vector3 center = Position.ToVector3Shifted();
            targets = (from p in Map.mapPawns.AllPawnsSpawned
                where p != caster && !p.Dead && p.HostileTo(caster)
                    && (p.DrawPos - center).MagnitudeHorizontal() <= sigilProps.radius
                orderby p.thingIDNumber
                select p).ToList();
            ticksUntilNext = 1;
        }

        private void LaunchSpear(Pawn target)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_JudgmentSpear");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_JudgmentSpear 定义，无法发射审判光矛");
                return;
            }
            Thing_MMTJudgmentSpear spear = (Thing_MMTJudgmentSpear)GenSpawn.Spawn(def, target.Position, Map);
            spear.Setup(caster, target, sigilProps);
        }

        /// <summary>自绘：脉冲预警圈（半径=法阵）+ 中央旋转放大符咒。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (sigilProps == null || Map != Find.CurrentMap || age > sigilTicks)
            {
                return;
            }
            MMTDelayedStrikeUtil.DrawWarningCircle(Position, sigilProps.radius, sigilProps.warningTint, age);
            if (sigilMat != null)
            {
                float t = age / (float)Mathf.Max(1, sigilTicks);
                float size = Mathf.Lerp(2f, sigilProps.radius * 1.1f, MMTSweepBeamUtil.Smooth01(t));
                Vector3 pos = Position.ToVector3Shifted();
                pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(pos, Quaternion.AngleAxis(age * 1.5f, Vector3.up), new Vector3(size, 1f, size)), sigilMat, 0);
            }
        }
    }

    /// <summary>
    /// 审判光矛：自目标以北"高空"压落（视觉高度 = +Z 北偏），落地对锁定的 pawn
    /// 结算一次重击（无视走位，与原作一致）+ 闪光 + 音效后自毁。
    /// </summary>
    public class Thing_MMTJudgmentSpear : Thing
    {
        private Thing caster;
        private Pawn target;
        private CompProperties_MMTJudgmentSpears spearProps;
        private int age;
        private int fallTicks = 1;
        private Material spearMat;
        private bool loadedFromSave;

        public void Setup(Thing caster, Pawn target, CompProperties_MMTJudgmentSpears p)
        {
            this.caster = caster;
            this.target = target;
            spearProps = p;
            fallTicks = Mathf.Max(1, p.spearFallTicks);
            if (!p.spearTexPath.NullOrEmpty())
            {
                spearMat = MaterialPool.MatFrom(p.spearTexPath, ShaderDatabase.MoteGlow, p.spearTint);
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (spearProps == null || Map == null)
            {
                Destroy();
                return;
            }
            if (loadedFromSave)
            {
                // 读档兜底：参数已丢失，直接结算保守伤害
                Strike(20f, 0.5f);
                Destroy();
                return;
            }
            age++;
            if (age >= fallTicks)
            {
                Strike(spearProps.damage, spearProps.armorPenetration);
                Destroy();
            }
        }

        private void Strike(float damage, float armorPenetration)
        {
            Map map = Map;
            if (target != null && target.Spawned && !target.Dead)
            {
                DamageDef def = spearProps != null && !spearProps.damageDefName.NullOrEmpty()
                    ? DefDatabase<DamageDef>.GetNamedSilentFail(spearProps.damageDefName)
                    : null;
                target.TakeDamage(new DamageInfo(def ?? DamageDefOf.Blunt, damage, armorPenetration,
                    -1f, caster, null, null, DamageInfo.SourceCategory.ThingOrUnknown, null, true, true));
                FleckMaker.Static(target.DrawPos, map, FleckDefOf.ExplosionFlash, 2.2f);
                SoundDef sound = spearProps != null && !spearProps.impactSoundDefName.NullOrEmpty()
                    ? DefDatabase<SoundDef>.GetNamedSilentFail(spearProps.impactSoundDefName)
                    : DefDatabase<SoundDef>.GetNamedSilentFail("Explosion_Stun");
                if (sound != null)
                {
                    SoundStarter.PlayOneShot(sound, new TargetInfo(target.Position, map));
                }
            }
        }

        /// <summary>自绘光矛：从目标以北 spearHeightCells 格"高空"竖直压落（细长条带）。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (spearMat == null || spearProps == null || Map != Find.CurrentMap)
            {
                return;
            }
            float t = Mathf.Clamp01(age / (float)fallTicks);
            Vector3 pos = Position.ToVector3Shifted();
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            pos.z += spearProps.spearHeightCells * (1f - t);
            float length = Mathf.Lerp(4f, 1.6f, t);
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(spearProps.spearWidth, 1f, length)), spearMat, 0);
        }
    }
}
