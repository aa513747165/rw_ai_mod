using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 功能性建筑陷阱框架 ==========
    // 扩展原版陷阱：12 种功能 × 4 科技阶（机关 TA / 工业 TB / 太空 TC / 自动化 TD），
    // 全部由 tools/build_mmt_traps.py 生成 XML（MMT_Buildings_Traps.xml 为生成物）。
    // 性能设计：1.7 基类 Building_Trap 每 tick 扫描本格新进 pawn 触发（武装待命零开销），
    // 效果只在 Spring 触发瞬间执行一帧。TA~TC 触发即毁（同原版）；TD 自动化：
    // 触发后进入再武装倒计时（仅再武装期间 tick + 耗电，断电暂停），计时满自动恢复。
    // 效果参数全部走 DefModExtension_MMTTrapEffect XML，C# 不硬编码数值。
    // 1.7 注意：stagger 已弱化为按 StaggerMoveSpeedFactor(0.17) 龟速爬行而非定身，
    // 冰冻的"当场冻结"须用 stunner.StunFor 真定身（FullBodyBusy 阻断移动与作业）。

    /// <summary>陷阱效果类型。</summary>
    public enum MMTTrapEffectKind
    {
        /// <summary>直接伤害（radius=0 仅触发者，>0 波及半径内敌对 pawn）。</summary>
        Damage,
        /// <summary>原版爆炸结算（GenExplosion；爆炸/燃烧/EMP 三系共用）。</summary>
        Explosion,
        /// <summary>挂 Hediff（可叠眩晕定身/踉跄减速；冰冻/减速/酸蚀/流血/迷烟/灵能共用）。</summary>
        Hediff,
        /// <summary>连锁闪电（调 SkillFX 的 MMTChainLightningUtil）。</summary>
        ChainLightning,
    }

    /// <summary>单条陷阱效果（XML 配置，一个陷阱可挂多条）。</summary>
    public class MMTTrapEffectEntry
    {
        public MMTTrapEffectKind kind = MMTTrapEffectKind.Damage;
        /// <summary>作用半径（格）：0 = 仅触发者；>0 = 半径内敌对 pawn（爆炸为爆炸半径）。</summary>
        public float radius;
        public string damageDefName;
        public float damageAmount;
        public float armorPenetration;
        public string hediffDefName;
        public float hediffSeverity;
        /// <summary>Hediff 持续时间 tick（写回 HediffComp_Disappears 计时）。</summary>
        public int hediffTicks = 300;
        /// <summary>true = hediff 严重度累加（毒素类反复触发叠毒）；false = 取较高者刷新。</summary>
        public bool hediffAccumulate;
        /// <summary>踉跄减速 tick（1.7 stagger=爬行减速，非定身；灵能恍惚用，0 = 不给）。</summary>
        public int staggerTicks;
        /// <summary>眩晕定身 tick（StunFor 真硬控，冰冻冻结用，0 = 不眩晕）。</summary>
        public int stunTicks;
        /// <summary>雷链：额外弹跳次数 / 每次弹跳最大距离（格）。</summary>
        public int bounceCount;
        public float bounceRange = 5f;
        /// <summary>雷链电弧染色（XML 逗号分隔 r,g,b；缺省淡蓝）。</summary>
        public string arcTint;

        public DamageDef DamageDef => damageDefName.NullOrEmpty()
            ? null
            : DefDatabase<DamageDef>.GetNamedSilentFail(damageDefName);

        public HediffDef HediffDef => hediffDefName.NullOrEmpty()
            ? null
            : DefDatabase<HediffDef>.GetNamedSilentFail(hediffDefName);
    }

    /// <summary>陷阱效果与自动化配置（挂在 ThingDef.modExtensions）。</summary>
    public class DefModExtension_MMTTrapEffect : DefModExtension
    {
        public List<MMTTrapEffectEntry> effects = new List<MMTTrapEffectEntry>();
        /// <summary>触发音效（缺省原版 TrapSpring）。</summary>
        public string soundDefName;
        /// <summary>>0 = 自动化陷阱：触发后不销毁，进入该时长的再武装倒计时。</summary>
        public int autoRearmTicks;
        /// <summary>再武装期间贴图（自动化陷阱必填）。</summary>
        public string disarmedTexPath;
        /// <summary>再武装期间耗电 W（武装待命零耗电）。</summary>
        public float rearmPowerW = 300f;
    }

    /// <summary>
    /// 功能性陷阱建筑：原版触发判定（隐蔽/动物感知/友军免疫/弹簧概率）全走基类，
    /// Spring 只负责按 XML 效果条目结算一帧效果；自动化版本触发后倒计时再武装。
    /// </summary>
    public class Building_MMTTrapEffect : Building_Trap
    {
        private bool armed = true;
        private int rearmTicksLeft;
        private CompPowerTrader powerComp;
        private Graphic graphicDisarmed;

        private DefModExtension_MMTTrapEffect Ext => def.GetModExtension<DefModExtension_MMTTrapEffect>();

        /// <summary>再武装期间贴图切换（armed 走 def.graphic 本体）。</summary>
        public override Graphic Graphic
        {
            get
            {
                if (armed || Ext?.disarmedTexPath.NullOrEmpty() != false)
                {
                    return base.Graphic;
                }
                if (graphicDisarmed == null)
                {
                    graphicDisarmed = GraphicDatabase.Get<Graphic_Single>(Ext.disarmedTexPath,
                        ShaderDatabase.Cutout, def.graphicData.drawSize, Color.white);
                }
                return graphicDisarmed;
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            powerComp = GetComp<CompPowerTrader>();
            UpdatePower();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref armed, "armed", true);
            Scribe_Values.Look(ref rearmTicksLeft, "rearmTicksLeft");
        }

        /// <summary>触发效果（1.7 基类 Spring 只调 SpringSub + 按 trapDestroyOnSpring 销毁，
        /// 音效须自播；TA~TC 置 true 触发即毁，TD 置 false 转再武装倒计时）。</summary>
        protected override void SpringSub(Pawn p)
        {
            if (!armed)
            {
                return;
            }
            DefModExtension_MMTTrapEffect ext = Ext;
            if (ext == null)
            {
                return;
            }
            // 1.7 基类 Spring 不再播音效（原版子类自播 TrapSpring），缺省补同款
            SoundDef sound = ext.soundDefName.NullOrEmpty()
                ? SoundDefOf.TrapSpring
                : DefDatabase<SoundDef>.GetNamedSilentFail(ext.soundDefName);
            sound?.PlayOneShot(new TargetInfo(Position, Map));
            foreach (MMTTrapEffectEntry entry in ext.effects)
            {
                ApplyEntry(entry, p);
            }
            if (ext.autoRearmTicks > 0)
            {
                armed = false;
                rearmTicksLeft = ext.autoRearmTicks;
                UpdatePower();
                NotifyMeshDirty();
            }
        }

        /// <summary>再武装倒计时：仅此期间 tick；断电暂停。</summary>
        protected override void Tick()
        {
            base.Tick();
            if (armed || rearmTicksLeft <= 0)
            {
                return;
            }
            if (powerComp != null && !powerComp.PowerOn)
            {
                return;
            }
            if (--rearmTicksLeft <= 0)
            {
                armed = true;
                UpdatePower();
                NotifyMeshDirty();
            }
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!armed)
            {
                string line = "再武装中：还需 " + rearmTicksLeft.ToStringTicksToPeriod();
                if (powerComp != null && !powerComp.PowerOn)
                {
                    line += "（断电暂停）";
                }
                return text.NullOrEmpty() ? line : text + "\n" + line;
            }
            return text;
        }

        /// <summary>仅再武装期间耗电，武装待命零耗电。</summary>
        private void UpdatePower()
        {
            if (powerComp != null)
            {
                powerComp.PowerOutput = armed ? 0f : -(Ext?.rearmPowerW ?? 300f);
            }
        }

        private void NotifyMeshDirty()
        {
            if (Map != null)
            {
                Map.mapDrawer.MapMeshDirty(Position, MapMeshFlagDefOf.Things);
            }
        }

        // ---- 效果条目结算 ----

        private void ApplyEntry(MMTTrapEffectEntry entry, Pawn trigger)
        {
            switch (entry.kind)
            {
                case MMTTrapEffectKind.Explosion:
                    GenExplosion.DoExplosion(Position, Map, Mathf.Max(0.9f, entry.radius),
                        entry.DamageDef ?? DamageDefOf.Bomb, this,
                        damAmount: Mathf.RoundToInt(entry.damageAmount),
                        armorPenetration: entry.armorPenetration,
                        weapon: def);
                    break;
                case MMTTrapEffectKind.Damage:
                    foreach (Pawn target in CollectTargets(entry.radius, trigger))
                    {
                        DamageInfo dinfo = new DamageInfo(entry.DamageDef ?? DamageDefOf.Stab,
                            entry.damageAmount, entry.armorPenetration, -1f, this, weapon: def);
                        target.TakeDamage(dinfo);
                    }
                    break;
                case MMTTrapEffectKind.Hediff:
                    ApplyHediffEntry(entry, trigger);
                    break;
                case MMTTrapEffectKind.ChainLightning:
                    ApplyChainEntry(entry, trigger);
                    break;
            }
        }

        private void ApplyHediffEntry(MMTTrapEffectEntry entry, Pawn trigger)
        {
            HediffDef hediffDef = entry.HediffDef;
            foreach (Pawn target in CollectTargets(entry.radius, trigger))
            {
                if (hediffDef != null)
                {
                    Hediff hediff = MMTAbilityUtil.ApplyOrRefreshHediff(target, hediffDef);
                    // 累加类（毒素）叠量；其余取较高者刷新
                    hediff.Severity = entry.hediffAccumulate
                        ? Mathf.Min(1f, hediff.Severity + entry.hediffSeverity)
                        : Mathf.Max(hediff.Severity, entry.hediffSeverity);
                    if (hediff is HediffWithComps hwc)
                    {
                        HediffComp_Disappears dis = hwc.TryGetComp<HediffComp_Disappears>();
                        if (dis != null)
                        {
                            dis.ticksToDisappear = entry.hediffTicks;
                        }
                    }
                }
                if (entry.stunTicks > 0 && !target.Downed)
                {
                    // 真定身（FullBodyBusy）：1.7 stagger 只剩爬行减速，硬控必须 StunFor
                    target.stances.stunner.StunFor(entry.stunTicks, this);
                }
                if (entry.staggerTicks > 0 && !target.Downed)
                {
                    target.stances.stagger.StaggerFor(entry.staggerTicks);
                }
            }
        }

        private void ApplyChainEntry(MMTTrapEffectEntry entry, Pawn trigger)
        {
            if (trigger == null)
            {
                return;
            }
            MMTChainParams p = new MMTChainParams
            {
                bounceCount = entry.bounceCount,
                bounceRange = entry.bounceRange,
                damage = entry.damageAmount,
                armorPenetration = entry.armorPenetration,
            };
            if (!entry.arcTint.NullOrEmpty())
            {
                string[] rgb = entry.arcTint.Split(',');
                if (rgb.Length == 3
                    && float.TryParse(rgb[0], out float r)
                    && float.TryParse(rgb[1], out float g)
                    && float.TryParse(rgb[2], out float b))
                {
                    p.arcTint = new Color(r, g, b);
                }
            }
            MMTChainLightningUtil.Fire(this, trigger, p);
        }

        /// <summary>目标集：radius=0 仅触发者；>0 为半径内对本派系敌对的 pawn（含触发者）。</summary>
        private IEnumerable<Pawn> CollectTargets(float radius, Pawn trigger)
        {
            if (radius <= 0f || Map == null)
            {
                if (trigger != null)
                {
                    yield return trigger;
                }
                yield break;
            }
            bool yielded = false;
            foreach (Pawn p in MMTAoETargetPreview.RawPawnsInRadius(Map, Position, radius))
            {
                if (p.Faction != null && p.Faction != Faction && p.HostileTo(this))
                {
                    yielded = true;
                    yield return p;
                }
            }
            if (!yielded && trigger != null)
            {
                yield return trigger;
            }
        }
    }
}
