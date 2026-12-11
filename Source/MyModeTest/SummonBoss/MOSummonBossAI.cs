using System;
using System.Collections.Generic;
using ManaOdyssey;
using RimWorld;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>MO 法术条目的施放模式（对应 SpellRun 的两条入口）。</summary>
    public enum MMTMOBossCastMode
    {
        /// <summary>即时施放（SpellRun.Throw()）：无施法圈、无读条，小技能用。</summary>
        Throw,
        /// <summary>带施法圈读条施放（SpellRun.CastFromSource()），大招用，视觉与 MO 法师一致。</summary>
        CastFromSource,
    }

    /// <summary>
    /// MO 召唤生物 Boss 技能表条目（挂 CompProperties_MOSummonBossAI 的 skills 列表）。
    /// spell 与 ability 二选一：spell = MO 原版法术（走 MO SpellRun 管线，演出/数值由 MO DLL 保证）；
    /// ability = MMT SkillFX 新增技能（走原版 Ability 体系）。追加/修改技能只改补丁 XML。
    /// </summary>
    public class MMTMOBossSkillEntry
    {
        /// <summary>MO SpellDef defName（原版法术条目）。</summary>
        public string spell;
        /// <summary>MMT AbilityDef defName（新增技能条目，可选）。</summary>
        public string ability;
        /// <summary>冷却秒数（两条管线统一由本调度器节流）。</summary>
        public float cooldownSeconds = 10f;
        /// <summary>施放模式（仅 spell 条目有效）。</summary>
        public MMTMOBossCastMode mode = MMTMOBossCastMode.Throw;
        /// <summary>法术等级（仅 spell 条目，1~5，对应 MO 召唤 hediff 的等级缩放）。</summary>
        public int level = 5;
        /// <summary>法术强度（仅 spell 条目，MO potency，尺寸/时长缩放）。</summary>
        public float potency = 1f;
        /// <summary>伤害倍率（仅 spell 条目，MO damage）。</summary>
        public float damage = 1f;
        /// <summary>索敌半径（格）：范围内无敌对目标不放。</summary>
        public float maxRange = 25f;
    }

    /// <summary>MO 召唤生物 Boss AI 参数（XPath 追加到 MO 原作 race 的 comps 上，见 Patches/MMT_Patch_MOSummonBoss.xml）。</summary>
    public class CompProperties_MOSummonBossAI : CompProperties
    {
        /// <summary>技能表（按优先级排列，前面的先放）。</summary>
        public List<MMTMOBossSkillEntry> skills = new List<MMTMOBossSkillEntry>();
        /// <summary>AI 决策间隔（tick）。</summary>
        public int thinkInterval = 30;

        public CompProperties_MOSummonBossAI()
        {
            compClass = typeof(CompMOSummonBossAI);
        }
    }

    /// <summary>
    /// MO 召唤生物 Boss AI 决策层（敌对 Boss 化）：周期性按技能表决定「何时放、对谁放」。
    /// MO 法术条目直接 new SpellRun（caster=source=Boss 自己）调 Throw()/CastFromSource()——
    /// 与 MO 自己的召唤物施法（HediffComp_Summoned.Throw → RunOf）同路径，
    /// 演出与数值 100% 由 AManaOdyssey.dll 保证；MMT 能力条目走原版 Ability job。
    ///
    /// 隔离门禁：本 comp 只在 pawn 属于 MMT_Monster 派系时工作（MMT 敌对生成）。
    /// MO 玩家侧召唤物同 race 但派系不符，comp 全程静默——MO 原有逻辑零改动。
    ///
    /// MO 管线核实结论（AManaOdyssey/ManaCast/SpellRun.cs + Summons.cs）：
    /// - SpellRun 字段全公开，MO 召唤物就是这么 new 出来的；Throw() 只需 source（生成的 Thing），
    ///   CastFromSource() 另需 caster != null（Boss pawn 即可，ManaCastUtility 对非法师全程空回退不 NRE）；
    /// - 法术效果对 caster 全空值安全；敌我判定走 HostileTo(caster)，spirit/弹体阵营取 caster?.Faction；
    /// - Held（channel>0）/Self/Line 法术不适合投掷，加载时校验跳过（对齐 SummonSpell.Throwable 语义）。
    /// </summary>
    public class CompMOSummonBossAI : ThingComp
    {
        private CompProperties_MOSummonBossAI Props => (CompProperties_MOSummonBossAI)props;

        /// <summary>每条技能的下次可放 tick（与 Props.skills 对齐，惰性初始化）。</summary>
        private List<int> nextCastTick;
        /// <summary>技能条目缓存（defName 解析一次）。</summary>
        private List<Entry> entries;
        /// <summary>已报过错的条目（缺 defName/不可投掷），避免刷屏。</summary>
        private readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>解析后的技能条目。</summary>
        private class Entry
        {
            public MMTMOBossSkillEntry xml;
            public SpellDef spell;          // MO 法术（spell 条目）
            public AbilityDef ability;      // MMT 能力（ability 条目）
            public bool usable;             // 校验通过才参与轮转
            public int nextTick;            // 下次可放 tick（Scribe 走 nextCastTick 列表）
        }

        /// <summary>隔离门禁：只对 MMT_Monster 派系的敌对 Boss 生效。</summary>
        private bool IsBossPawn(Pawn p)
        {
            Faction monster = MMTMonsterFaction.Get;
            return p != null && monster != null && p.Faction == monster;
        }

        /// <summary>惰性解析技能表（Def 库加载完成后才可查 defName）。</summary>
        private void EnsureEntries()
        {
            if (entries != null)
            {
                return;
            }
            entries = new List<Entry>();
            foreach (MMTMOBossSkillEntry xml in Props.skills)
            {
                Entry e = new Entry { xml = xml };
                if (!xml.spell.NullOrEmpty())
                {
                    e.spell = DefDatabase<SpellDef>.GetNamedSilentFail(xml.spell);
                    if (e.spell == null)
                    {
                        WarnOnce(xml.spell, "MO SpellDef 不存在");
                    }
                    else if (!Throwable(e.spell, xml.spell))
                    {
                        // WarnOnce 已在 Throwable 内按原因报错
                    }
                    else
                    {
                        e.usable = true;
                    }
                }
                else if (!xml.ability.NullOrEmpty())
                {
                    e.ability = DefDatabase<AbilityDef>.GetNamedSilentFail(xml.ability);
                    if (e.ability == null)
                    {
                        WarnOnce(xml.ability, "MMT AbilityDef 不存在");
                    }
                    else
                    {
                        e.usable = true;
                    }
                }
                else
                {
                    WarnOnce("(空条目)", "spell 与 ability 均为空");
                }
                entries.Add(e);
            }
            // 读档恢复的冷却对齐：存档列表长度变化时以长为准补 0
            if (nextCastTick == null)
            {
                nextCastTick = new List<int>();
            }
            while (nextCastTick.Count < entries.Count)
            {
                nextCastTick.Add(0);
            }
            for (int i = 0; i < entries.Count; i++)
            {
                entries[i].nextTick = nextCastTick[i];
            }
        }

        /// <summary>不可投掷法术判定（对齐 MO SummonSpell.Throwable 语义）：无 cast 块、Held、Self/Line 瞄准、
        /// 近战、耗魂、机械专用、无 steps。返回 false 时已按需报错。</summary>
        private bool Throwable(SpellDef spell, string defName)
        {
            SpellCast c = spell.cast;
            if (c == null)
            {
                WarnOnce(defName, "法术无 cast 块");
                return false;
            }
            if (c.Held || c.melee || c.souls > 0 || c.mechs || c.aim == SpellAim.Self || c.aim == SpellAim.Line)
            {
                WarnOnce(defName, "法术不适合 Boss 投掷（Held/melee/souls/mechs/Self/Line）");
                return false;
            }
            if (spell.steps.NullOrEmpty())
            {
                WarnOnce(defName, "法术无 steps 演出");
                return false;
            }
            return true;
        }

        /// <summary>同一法术/条目只报一次错。</summary>
        private void WarnOnce(string key, string reason)
        {
            if (warned.Add(key))
            {
                Log.Warning($"[MMT] MO Boss 技能条目 {key} 无效：{reason}（已跳过该条目）");
            }
        }

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (delta != Props.thinkInterval)
            {
                return;
            }
            Pawn pawn = parent as Pawn;
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.Map == null || pawn.InMentalState)
            {
                return;
            }
            if (!IsBossPawn(pawn))
            {
                return;     // MO 玩家侧召唤物：全程静默（隔离门禁）
            }
            EnsureEntries();
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                if (!e.usable || now < e.nextTick)
                {
                    continue;
                }
                if (TryCast(pawn, e, now))
                {
                    e.nextTick = now + (int)(e.xml.cooldownSeconds * 60f);
                    nextCastTick[i] = e.nextTick;
                    return;     // 一次决策只放一发，避免齐发
                }
            }
        }

        /// <summary>按条目类型施放一次：spell 走 MO SpellRun 管线，ability 走原版 Ability job。</summary>
        private bool TryCast(Pawn boss, Entry e, int now)
        {
            Pawn target = FindTarget(boss, e.xml.maxRange);
            if (target == null)
            {
                return false;
            }
            if (e.spell != null)
            {
                SpellRun run = new SpellRun
                {
                    caster = boss,
                    source = boss,
                    spell = e.spell,
                    level = e.xml.level,
                    potency = e.xml.potency,
                    damage = e.xml.damage,
                    target = new LocalTargetInfo(target),
                };
                try
                {
                    return e.xml.mode == MMTMOBossCastMode.CastFromSource ? run.CastFromSource() : run.Throw();
                }
                catch (Exception ex)
                {
                    WarnOnce(e.xml.spell, $"施放异常：{ex.Message}");
                    return false;
                }
            }
            if (e.ability != null)
            {
                if (boss.abilities == null)
                {
                    return false;
                }
                Ability ab = boss.abilities.GetAbility(e.ability);
                if (ab == null)
                {
                    // 首次需要时补发（防御：comp 挂了但生成流程未授予）
                    boss.abilities.GainAbility(e.ability);
                    ab = boss.abilities.GetAbility(e.ability);
                }
                if (ab == null || ab.OnCooldown || !ab.verb.Available() || !ab.verb.CanHitTarget(target))
                {
                    return false;
                }
                Job job = ab.GetJob(new LocalTargetInfo(target), new LocalTargetInfo(target));
                if (job == null)
                {
                    return false;
                }
                boss.jobs.TryTakeOrderedJob(job);
                return true;
            }
            return false;
        }

        /// <summary>半径内最近的可视敌对 pawn（玩家派系/敌对单位），无目标返回 null。</summary>
        private Pawn FindTarget(Pawn boss, float radius)
        {
            Pawn best = null;
            float bestSq = float.MaxValue;
            foreach (Pawn p in MMTAbilityUtil.PawnsInRadius(boss.Position, boss.Map, radius, boss, false, false))
            {
                if (p.Downed || p.Position.Fogged(boss.Map))
                {
                    continue;
                }
                if (!GenSight.LineOfSight(boss.Position, p.Position, boss.Map, true))
                {
                    continue;
                }
                float d = (p.Position - boss.Position).LengthHorizontalSquared;
                if (d < bestSq)
                {
                    bestSq = d;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>存档/读档：冷却列表持久化（按技能表顺序对齐）。</summary>
        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Collections.Look(ref nextCastTick, "mmtMoBossCd", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                nextCastTick = nextCastTick ?? new List<int>();
            }
        }
    }
}
