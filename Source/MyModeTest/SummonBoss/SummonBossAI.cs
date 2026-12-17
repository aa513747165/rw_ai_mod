using System.Collections.Generic;
using RimWorld;
using RimWorldSummons;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>
    /// 召唤兽 Boss AI 参数（挂到原作 race 的 comps 上，见 Patches/MMT_Patch_SummonsBoss.xml）。
    /// 数值均可 XML 覆盖，C# 只留兜底默认。
    /// </summary>
    public class CompProperties_SummonBossAI : CompProperties
    {
        /// <summary>AI 决策间隔（tick）。</summary>
        public int thinkInterval = 30;
        /// <summary>进入战斗多少 tick 后允许放终章。</summary>
        public int finaleDelayTicks = 3600;
        /// <summary>终章放完后的冷却 tick（原作终章靠狂喜充能门槛，敌对 Boss 无 bond 由本字段替代）。</summary>
        public int finaleCooldownTicks = 18000;
        /// <summary>索敌/技能最大射程（格），超出视为无目标。</summary>
        public float acquireRadius = 45f;

        public CompProperties_SummonBossAI()
        {
            compClass = typeof(CompSummonBossAI);
        }
    }

    /// <summary>
    /// 召唤兽 Boss AI 决策层（敌对 Boss 化）：周期性读原作 CompSummoned 的三个冷却字段
    /// （basicReadyTick/specialReadyTick/natureReadyTick，由原作 JobDriver/静态方法自己写回，
    /// AI 只读），按技能表决定「何时放、对谁放」，触发路径与原作 gizmo 完全一致
    /// （TryTakeOrderedJob / 直接调静态方法），演出与数值 100% 由原作 RimWorldSummons.dll 保证。
    ///
    /// 原作机制核实结论（docs/temp/summons_src 反编译）：
    /// - 敌对 Boss 不走 SummonUtility.Spawn/Bind（强制玩家阵营），生命周期看门狗只扫玩家阵营，天然豁免；
    /// - 终章 JobDriver 对 bond 判空不 NRE，AI 用 finaleDelay/finaleCooldown 替代狂喜充能门槛；
    /// - MercenaryPrice 强依赖 bond（NRE）且弹窗，跳过；SkyFlight 纯手动运载，跳过；
    /// - MasterHand 目标必须 IsColonist（敌对 Boss 没有殖民者友军），跳过；
    /// - PolarNight 的 SisterOf 走 bond 找不到另一只，AI 自行在图上找姐妹并分别派双 job。
    /// </summary>
    public class CompSummonBossAI : ThingComp
    {
        // ── 技能描述 ────────────────────────────────────────────────

        /// <summary>目标类型。</summary>
        internal enum TargetKind { Self, Cell, EnemyPawn, FriendPawn }

        /// <summary>冷却槽（对应 CompSummoned 的公开字段）。</summary>
        internal enum CoolSlot { None, Basic, Special, Nature }

        /// <summary>直接调用 id（无 job 的原作技能，走公开静态方法）。</summary>
        internal enum DirectAction { None, AbyssHoldArea, AbyssHoldPull, CleansingBreath, CallRain, Discharge, IceNova }

        internal class SkillEntry
        {
            public string jobDefName;          // 走 job 的技能（null 表示直接调用）
            public string label;               // 显示名（Dev 操控菜单/gizmo 用）
            public TargetKind target;
            public CoolSlot slot;
            public DirectAction direct = DirectAction.None;
            public float effectRadius;         // Cell 类技能的 AoE 半径（用于选最密格）
            public bool needsWoundedFriend;    // 有受伤友军才放（Mend/HealingLight）
            public bool needsDiseasedFriend;   // 有可驱疾病友军才放（CleansingBreath）
            public float maxRange = 45f;       // 目标获取半径
        }

        /// <summary>每只 Boss 的技能表：普通技能按优先级排列（前面的先放）。</summary>
        private class BossSkills
        {
            public List<SkillEntry> normal = new List<SkillEntry>();
            public SkillEntry finale;          // 终章（无 bond 充能，走 MMT 自定节奏）
            public bool finaleIsPolarNight;    // Sisters 终章特殊：需要姐妹在场并派双 job
        }

        // ── 状态 ────────────────────────────────────────────────────

        private int combatSinceTick = -1;      // 首次发现敌人的 tick（终章计时起点）
        private int nextFinaleTick;            // 下一次允许放终章的 tick
        private int nextCremateTick;           // Cremate 无冷却字段，自限节奏
        private int thinkCounter;

        private CompProperties_SummonBossAI Props => (CompProperties_SummonBossAI)props;
        private Pawn Boss => (Pawn)parent;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref combatSinceTick, "mmtBossCombatSince", -1);
            Scribe_Values.Look(ref nextFinaleTick, "mmtBossNextFinale", 0);
            Scribe_Values.Look(ref nextCremateTick, "mmtBossNextCremate", 0);
            Scribe_Values.Look(ref thinkCounter, "mmtBossThinkCounter", 0);
        }

        // ── 主循环 ──────────────────────────────────────────────────

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            thinkCounter += delta;
            if (thinkCounter < Props.thinkInterval)
                return;
            thinkCounter = 0;

            Pawn boss = Boss;
            // 敌对 Boss 才由本 AI 驱动（玩家阵营的原作召唤物保持原样手动/召唤者 AI）
            if (boss == null || !boss.Spawned || boss.Dead || boss.Downed)
                return;
            if (boss.Faction == null || boss.Faction == Faction.OfPlayer)
                return;
            // 正在执行技能 job 时不重复派单（QueuedJob 节点会执行已派 job）
            Job cur = boss.CurJob;
            if (cur != null && cur.def.defName != null && cur.def.defName.StartsWith("Summons_"))
                return;

            BossSkills skills = SkillsFor(boss.def.defName);
            if (skills == null)
                return;

            Map map = boss.Map;
            bool hasEnemy = HasEnemyNear(boss, map, Props.acquireRadius);
            int now = Find.TickManager.TicksGame;

            if (hasEnemy)
            {
                if (combatSinceTick < 0)
                    combatSinceTick = now;
            }
            else
            {
                combatSinceTick = -1;
            }

            // 终章：进战 finaleDelayTicks 后且终章冷却就绪
            if (skills.finale != null && hasEnemy && combatSinceTick >= 0
                && now - combatSinceTick >= Props.finaleDelayTicks && now >= nextFinaleTick)
            {
                if (TryCast(boss, map, skills.finale, skills.finaleIsPolarNight))
                {
                    nextFinaleTick = now + Props.finaleCooldownTicks;
                    return;
                }
            }

            // 普通技能：按优先级第一个满足条件且冷却就绪的放
            for (int i = 0; i < skills.normal.Count; i++)
            {
                SkillEntry s = skills.normal[i];
                // Cremate 原作无冷却字段，AI 自限节奏避免见尸就烧
                if (s.jobDefName == "Summons_Cremate" && now < nextCremateTick)
                    continue;
                if (!Ready(boss, s.slot))
                    continue;
                if (TryCast(boss, map, s, false))
                {
                    if (s.jobDefName == "Summons_Cremate")
                        nextCremateTick = now + 3000;
                    return;
                }
            }
        }

        // ── 冷却读取（AI 只读；写回由原作 JobDriver/静态方法负责） ──

        private static bool Ready(Pawn boss, CoolSlot slot)
        {
            if (slot == CoolSlot.None)
                return true;
            CompSummoned comp = ((ThingWithComps)boss).GetComp<CompSummoned>();
            if (comp == null)
                return false;
            int now = Find.TickManager.TicksGame;
            switch (slot)
            {
                case CoolSlot.Basic: return comp.basicReadyTick <= now;
                case CoolSlot.Special: return comp.specialReadyTick <= now;
                default: return comp.natureReadyTick <= now;
            }
        }

        // ── 施放 ────────────────────────────────────────────────────

        private bool TryCast(Pawn boss, Map map, SkillEntry s, bool polarNight)
        {
            // 直接调用类技能（无 job）
            if (s.direct != DirectAction.None)
                return TryDirect(boss, map, s);

            JobDef jobDef = DefDatabase<JobDef>.GetNamedSilentFail(s.jobDefName);
            if (jobDef == null)
                return false;

            switch (s.target)
            {
                case TargetKind.Self:
                    if (s.needsWoundedFriend && FindWoundedFriend(boss, map, 40f) == null)
                        return false;
                    Order(boss, jobDef);
                    return true;

                case TargetKind.Cell:
                {
                    IntVec3 cell;
                    if (!TryFindBestEnemyCell(boss, map, s.maxRange, s.effectRadius, out cell))
                        return false;
                    if (polarNight)
                        return TryCastPolarNight(boss, map, jobDef, cell);
                    Order(boss, jobDef, cell);
                    return true;
                }

                case TargetKind.EnemyPawn:
                {
                    Pawn foe = FindNearestEnemy(boss, map, s.maxRange);
                    if (foe == null)
                        return false;
                    Order(boss, jobDef, foe);
                    return true;
                }

                case TargetKind.FriendPawn:
                {
                    Pawn friend = FindWoundedFriend(boss, map, s.maxRange);
                    if (friend == null)
                        return false;
                    Order(boss, jobDef, friend);
                    return true;
                }
            }
            return false;
        }

        /// <summary>无 job 的原作技能：直接调静态方法（与原作 gizmo 的 action 同一路径）。</summary>
        private bool TryDirect(Pawn boss, Map map, SkillEntry s)
        {
            switch (s.direct)
            {
                case DirectAction.AbyssHoldArea:
                {
                    // 先收尾：已有被困敌人时拉取结算（Pull 无冷却，但要求场上有 Held 目标）
                    if (AbyssPullReady(boss, map))
                    {
                        AbyssHold.Pull(boss);
                        return true;
                    }
                    IntVec3 cell;
                    if (!TryFindBestEnemyCell(boss, map, s.maxRange, s.effectRadius, out cell))
                        return false;
                    int held = AbyssHold.HoldArea(boss, cell);
                    if (held > 0)
                    {
                        // HoldArea 内部不写冷却（原作写在 command action 里），AI 自写
                        CompSummoned comp = ((ThingWithComps)boss).GetComp<CompSummoned>();
                        if (comp != null)
                            comp.specialReadyTick = Find.TickManager.TicksGame + 600;
                        return true;
                    }
                    return false;
                }
                case DirectAction.CleansingBreath:
                    if (FindDiseasedFriend(boss, map, 8.5f) == null)
                        return false;   // 无病友时不调（避免原作弹 RejectInput 消息）
                    GroveNature.Breathe(boss);
                    return true;
                case DirectAction.CallRain:
                    TideNature.CallRain(boss);
                    return true;
                case DirectAction.Discharge:
                    if (!HasEnemyNear(boss, map, 9f))
                        return false;
                    StormHeart.Discharge(boss);
                    return true;
                case DirectAction.IceNova:
                    if (!HasEnemyNear(boss, map, 9f))
                        return false;
                    IceNova.Cast(boss);
                    return true;
            }
            return false;
        }

        /// <summary>Pull 时机：场上有被困敌人（HeldOn 扫描为 linq，30 tick 一次可接受）。</summary>
        private static bool AbyssPullReady(Pawn boss, Map map)
        {
            foreach (Pawn p in AbyssHold.HeldOn(map))
            {
                if (SummonUtility.IsFoe(boss, p) && !p.Downed)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Sisters 终章：原作的 PolarNight.Unleash 经 bond 找姐妹（敌对 Boss 无 bond），
        /// AI 自己在图上找另一只存活姐妹，照原作顺序分别派 Join/Lead 双 job。
        /// </summary>
        private bool TryCastPolarNight(Pawn boss, Map map, JobDef leadJob, IntVec3 cell)
        {
            string otherDef = boss.def.defName == "MMT_SummonBoss_Seylune" ? "MMT_SummonBoss_Vaelith" : "MMT_SummonBoss_Seylune";
            Pawn sister = null;
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p != boss && !p.Dead && !p.Downed && p.def.defName == otherDef)
                {
                    sister = p;
                    break;
                }
            }
            if (sister == null)
                return false;
            JobDef joinJob = DefDatabase<JobDef>.GetNamedSilentFail("Summons_PolarNightJoin");
            if (joinJob == null)
                return false;
            // 与 PolarNight.Unleash 一致：姐妹拿 Join(targetA=格, targetB=lead)，lead 拿主 job(targetA=格, targetB=姐妹)
            sister.jobs.TryTakeOrderedJob(JobMaker.MakeJob(joinJob, cell, boss), JobTag.Misc);
            boss.jobs.TryTakeOrderedJob(JobMaker.MakeJob(leadJob, cell, sister), JobTag.Misc);
            return true;
        }

        // ── 派 job（与原作 command action 同路径） ─────────────────

        private static void Order(Pawn boss, JobDef def)
        {
            boss.jobs.TryTakeOrderedJob(JobMaker.MakeJob(def), JobTag.Misc);
        }

        private static void Order(Pawn boss, JobDef def, LocalTargetInfo target)
        {
            boss.jobs.TryTakeOrderedJob(JobMaker.MakeJob(def, target), JobTag.Misc);
        }

        // ── Dev 操控（Debug 工具/DevMode gizmo 共用） ───────────────
        // 原作技能 gizmo 仅玩家阵营+bond 可见（CompSummoned.CompGetGizmosExtra 硬门禁），
        // 敌对 Boss 不显示任何技能属原作设计；这里由 MMT 补 Dev 展示与手动施放通道，
        // 施放仍走原作 JobDriver/静态方法（与 AI 同路径），仅无视 AI 节奏与冷却门禁。

        /// <summary>Dev 操控用技能条目。</summary>
        public class DevSkillEntry
        {
            public string label;             // 显示名
            public bool isFinale;            // 终章
            public int cooldownTicksLeft;    // 冷却剩余（仅展示，Dev 施放不门禁）
            public bool needsCellTarget;     // 需要选格
            public bool needsPawnTarget;     // 需要选 pawn（敌/友由 skill 决定）
            internal SkillEntry skill;
            internal bool polarNight;
        }

        /// <summary>Dev 模式下选中敌对 Boss 时显示技能面板（点击即施放/进入瞄准）。</summary>
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;
            if (!Prefs.DevMode)
                yield break;
            Pawn boss = Boss;
            if (boss == null || !boss.Spawned || boss.Faction == Faction.OfPlayer)
                yield break;   // 玩家阵营召唤物保持原作 gizmo
            foreach (DevSkillEntry e in DevSkillList())
            {
                DevSkillEntry entry = e;
                Command_Action cmd = new Command_Action();
                cmd.defaultLabel = entry.label + (entry.cooldownTicksLeft > 0
                    ? "（" + (entry.cooldownTicksLeft / 60f).ToString("F0") + "s）" : "");
                cmd.defaultDesc = "MMT Dev 操控：立即施放（无视 AI 节奏与冷却门禁，仍由原作 JobDriver/静态方法执行）。";
                cmd.icon = boss.def.uiIcon;
                cmd.Order = -100f;
                cmd.action = delegate { DevCastInteractive(entry); };
                yield return cmd;
            }
        }

        /// <summary>该 Boss 的全部技能（普通 + 终章），供 Dev 菜单/gizmo 展示。</summary>
        public List<DevSkillEntry> DevSkillList()
        {
            List<DevSkillEntry> list = new List<DevSkillEntry>();
            Pawn boss = Boss;
            BossSkills skills = boss != null ? SkillsFor(boss.def.defName) : null;
            if (skills == null)
                return list;
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < skills.normal.Count; i++)
                list.Add(MakeDevEntry(skills.normal[i], CooldownLeft(skills.normal[i].slot, now), false, false));
            if (skills.finale != null)
            {
                int left = nextFinaleTick > now ? nextFinaleTick - now : 0;
                list.Add(MakeDevEntry(skills.finale, left, true, skills.finaleIsPolarNight));
            }
            return list;
        }

        private static DevSkillEntry MakeDevEntry(SkillEntry s, int cooldownLeft, bool isFinale, bool polarNight)
        {
            return new DevSkillEntry
            {
                label = s.label ?? s.jobDefName ?? s.direct.ToString(),
                isFinale = isFinale,
                cooldownTicksLeft = cooldownLeft,
                needsCellTarget = polarNight || s.target == TargetKind.Cell,
                needsPawnTarget = s.target == TargetKind.EnemyPawn || s.target == TargetKind.FriendPawn,
                skill = s,
                polarNight = polarNight,
            };
        }

        private int CooldownLeft(CoolSlot slot, int now)
        {
            if (slot == CoolSlot.None)
                return 0;
            CompSummoned comp = ((ThingWithComps)Boss).GetComp<CompSummoned>();
            if (comp == null)
                return 0;
            int ready = slot == CoolSlot.Basic ? comp.basicReadyTick
                : slot == CoolSlot.Special ? comp.specialReadyTick
                : comp.natureReadyTick;
            return ready > now ? ready - now : 0;
        }

        /// <summary>Dev 点击入口：按技能目标类型进瞄准或直接施放。</summary>
        public void DevCastInteractive(DevSkillEntry e)
        {
            Pawn boss = Boss;
            if (e == null || boss == null || !boss.Spawned)
                return;
            if (e.needsCellTarget)
            {
                Find.Targeter.BeginTargeting(TargetingParameters.ForCell(),
                    delegate (LocalTargetInfo t) { DevCast(e, t); });
            }
            else if (e.needsPawnTarget)
            {
                TargetingParameters tp = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetLocations = false,
                    canTargetSelf = true,
                };
                Find.Targeter.BeginTargeting(tp,
                    delegate (LocalTargetInfo t) { DevCast(e, t); });
            }
            else
            {
                DevCast(e, LocalTargetInfo.Invalid);
            }
        }

        /// <summary>Dev 施放：显式目标、无视 AI 节奏/冷却；点了空格时按技能类型自动兜底选目标。</summary>
        public bool DevCast(DevSkillEntry e, LocalTargetInfo target)
        {
            Pawn boss = Boss;
            if (e == null || e.skill == null || boss == null || !boss.Spawned || boss.Dead || boss.Downed)
                return false;
            SkillEntry s = e.skill;
            Map map = boss.Map;
            if (s.direct != DirectAction.None)
                return DevDirect(boss, map, s, target);
            JobDef jobDef = DefDatabase<JobDef>.GetNamedSilentFail(s.jobDefName);
            if (jobDef == null)
                return false;
            if (e.polarNight)
                return TryCastPolarNight(boss, map, jobDef, target.IsValid ? target.Cell : boss.Position);
            switch (s.target)
            {
                case TargetKind.Self:
                    Order(boss, jobDef);
                    return true;
                case TargetKind.Cell:
                    Order(boss, jobDef, target.IsValid ? target.Cell : boss.Position);
                    return true;
                case TargetKind.EnemyPawn:
                {
                    Pawn foe = target.Pawn;
                    if (foe == null || foe.Dead || foe.Downed)
                        foe = FindNearestEnemy(boss, map, s.maxRange);
                    if (foe == null)
                        return false;
                    Order(boss, jobDef, foe);
                    return true;
                }
                case TargetKind.FriendPawn:
                {
                    Pawn friend = target.Pawn;
                    if (friend == null || friend.Dead || friend.Downed)
                        friend = FindWoundedFriend(boss, map, s.maxRange);
                    if (friend == null)
                        friend = boss;
                    Order(boss, jobDef, friend);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Dev 直放无 job 技能（AbyssHold 有被困敌人时优先拉取，与 AI 行为一致）。</summary>
        private bool DevDirect(Pawn boss, Map map, SkillEntry s, LocalTargetInfo target)
        {
            switch (s.direct)
            {
                case DirectAction.AbyssHoldArea:
                {
                    if (AbyssPullReady(boss, map))
                    {
                        AbyssHold.Pull(boss);
                        return true;
                    }
                    IntVec3 cell;
                    if (target.IsValid)
                        cell = target.Cell;
                    else if (!TryFindBestEnemyCell(boss, map, s.maxRange, s.effectRadius, out cell))
                        return false;
                    return AbyssHold.HoldArea(boss, cell) > 0;
                }
                case DirectAction.CleansingBreath:
                    GroveNature.Breathe(boss);
                    return true;
                case DirectAction.CallRain:
                    TideNature.CallRain(boss);
                    return true;
                case DirectAction.Discharge:
                    StormHeart.Discharge(boss);
                    return true;
                case DirectAction.IceNova:
                    IceNova.Cast(boss);
                    return true;
            }
            return false;
        }

        // ── 目标选取 ────────────────────────────────────────────────

        private static bool HasEnemyNear(Pawn boss, Map map, float radius)
        {
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (!p.Downed && SummonUtility.IsFoe(boss, p)
                    && p.Position.InHorDistOf(boss.Position, radius))
                    return true;
            }
            return false;
        }

        private static Pawn FindNearestEnemy(Pawn boss, Map map, float maxRange)
        {
            Pawn best = null;
            float bestDist = float.MaxValue;
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p.Downed || !SummonUtility.IsFoe(boss, p))
                    continue;
                float d = p.Position.DistanceToSquared(boss.Position);
                if (d < bestDist && d <= maxRange * maxRange)
                {
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>敌人最密格：以每个敌人为圆心数 effectRadius 内敌人数，取最大者的位置。</summary>
        private static bool TryFindBestEnemyCell(Pawn boss, Map map, float maxRange, float effectRadius, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            List<Pawn> foes = new List<Pawn>();
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (!p.Downed && SummonUtility.IsFoe(boss, p)
                    && p.Position.InHorDistOf(boss.Position, maxRange))
                    foes.Add(p);
            }
            if (foes.Count == 0)
                return false;
            int bestCount = 0;
            for (int i = 0; i < foes.Count; i++)
            {
                int count = 0;
                for (int j = 0; j < foes.Count; j++)
                {
                    if (foes[j].Position.InHorDistOf(foes[i].Position, effectRadius))
                        count++;
                }
                if (count > bestCount)
                {
                    bestCount = count;
                    cell = foes[i].Position;
                }
            }
            return cell.IsValid;
        }

        /// <summary>受伤友军（含自己）：同阵营、非倒地、SummaryHealth &lt; 1。</summary>
        private static Pawn FindWoundedFriend(Pawn boss, Map map, float maxRange)
        {
            Pawn best = null;
            float worstHealth = 0.98f;   // 只奶有明显伤势的
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p.Downed || p.Dead || p.Faction != boss.Faction)
                    continue;
                if (!p.Position.InHorDistOf(boss.Position, maxRange))
                    continue;
                float h = p.health.summaryHealth.SummaryHealthPercent;
                if (h < worstHealth)
                {
                    worstHealth = h;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>带可免疫疾病的友军（CleansingBreath 目标预判，避免空调用弹消息）。</summary>
        private static Pawn FindDiseasedFriend(Pawn boss, Map map, float maxRange)
        {
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p.Dead || p.Faction != boss.Faction)
                    continue;
                if (!p.Position.InHorDistOf(boss.Position, maxRange))
                    continue;
                List<Hediff> hediffs = p.health.hediffSet.hediffs;
                for (int j = 0; j < hediffs.Count; j++)
                {
                    if (hediffs[j].TryGetComp<HediffComp_Immunizable>() != null)
                        return p;
                }
            }
            return null;
        }

        // ── 技能表（数据源自 docs/temp/summons_src 反编译逐技能核实） ──

        private static Dictionary<string, BossSkills> table;

        private static BossSkills SkillsFor(string raceDefName)
        {
            if (table == null)
                BuildTable();
            BossSkills skills;
            return table.TryGetValue(raceDefName, out skills) ? skills : null;
        }

        private static void BuildTable()
        {
            table = new Dictionary<string, BossSkills>();

            // 灰烬之王 Varkhan：EmberRock 抛石 → Cremate 烧尸（无冷却字段，自限 3000 tick）；终章 Doomstar
            table["MMT_SummonBoss_Varkhan"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_EmberRock", label = "烬岩巨砾", target = TargetKind.Cell, slot = CoolSlot.Special, effectRadius = 2.9f },
                    new SkillEntry { jobDefName = "Summons_Cremate", label = "焚烬", target = TargetKind.Cell, slot = CoolSlot.None, effectRadius = 4.5f },
                },
                finale = new SkillEntry { jobDefName = "Summons_Doomstar", label = "终章·末日陨星", target = TargetKind.Cell, effectRadius = 11.5f },
            };

            // 深渊 Azrakh（anchored 站桩，不派移动 job）：AbyssHold 抓人+拉取；终章 Worldbreak
            table["MMT_SummonBoss_Azrakh"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { direct = DirectAction.AbyssHoldArea, label = "深渊之握/拉取", target = TargetKind.Cell, slot = CoolSlot.Special, effectRadius = 4.5f },
                },
                finale = new SkillEntry { jobDefName = "Summons_Worldbreak", label = "终章·世界崩裂", target = TargetKind.Self },
            };

            // 林地 Eiravel：VerdantPulse 自疗/领域 → Mend 奶友军 → CleansingBreath 驱病；终章 ElderTree
            table["MMT_SummonBoss_Eiravel"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_VerdantPulse", label = "翠蔓脉冲", target = TargetKind.Self, slot = CoolSlot.Special },
                    new SkillEntry { jobDefName = "Summons_Mend", label = "愈合", target = TargetKind.FriendPawn, slot = CoolSlot.Basic, needsWoundedFriend = true },
                    new SkillEntry { direct = DirectAction.CleansingBreath, label = "净化吐息", target = TargetKind.Self, slot = CoolSlot.Nature, needsDiseasedFriend = true },
                },
                finale = new SkillEntry { jobDefName = "Summons_ElderTree", label = "终章·远古之树", target = TargetKind.Cell, effectRadius = 6f },
            };

            // 圣辉 Isharu：GuardianRay 扇形 → HealingLight 群疗（有伤员才放）；终章 Judgment
            table["MMT_SummonBoss_Isharu"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_GuardianRay", label = "守护射线", target = TargetKind.Cell, slot = CoolSlot.Special, effectRadius = 5f },
                    new SkillEntry { jobDefName = "Summons_HealingLight", label = "治愈之光", target = TargetKind.Self, slot = CoolSlot.Nature, needsWoundedFriend = true },
                },
                finale = new SkillEntry { jobDefName = "Summons_Judgment", label = "终章·神圣审判", target = TargetKind.Cell, effectRadius = 12f },
            };

            // 潮汐 Kaethros：WaterPrison 囚笼 → CallRain 唤雨（3 天冷却，进战就放）；终章 Tsunami
            table["MMT_SummonBoss_Kaethros"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_WaterPrison", label = "水之牢狱", target = TargetKind.Cell, slot = CoolSlot.Special, effectRadius = 8f },
                    new SkillEntry { direct = DirectAction.CallRain, label = "唤雨", target = TargetKind.Self, slot = CoolSlot.Nature },
                },
                finale = new SkillEntry { jobDefName = "Summons_Tsunami", label = "终章·海啸", target = TargetKind.Cell, effectRadius = 7f },
            };

            // 锻炉 Ordrahm：AnvilWard 自甲 → ForgeBlessing 祝福友军；终章 BladeStorm（MasterHand 仅对殖民者，跳过）
            table["MMT_SummonBoss_Ordrahm"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_AnvilWard", label = "锻砧护壁", target = TargetKind.Self, slot = CoolSlot.Special },
                    new SkillEntry { jobDefName = "Summons_ForgeBlessing", label = "锻造祝福", target = TargetKind.FriendPawn, slot = CoolSlot.Basic },
                },
                finale = new SkillEntry { jobDefName = "Summons_BladeStorm", label = "终章·剑刃风暴", target = TargetKind.Cell, effectRadius = 12f },
            };

            // 佣兵 Raizan：Onslaught 突进斩；终章 MercenaryPrice 强依赖 bond（无 bond 必 NRE）跳过
            table["MMT_SummonBoss_Raizan"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_Onslaught", label = "猛袭", target = TargetKind.EnemyPawn, slot = CoolSlot.Special, maxRange = 30f },
                },
            };

            // 雷心 Saryth：BallLightning 雷球 → Discharge 近身放电；终章 Thunderstorm
            table["MMT_SummonBoss_Saryth"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_BallLightning", label = "球状闪电", target = TargetKind.Self, slot = CoolSlot.Special },
                    new SkillEntry { direct = DirectAction.Discharge, label = "放电", target = TargetKind.Self, slot = CoolSlot.Nature },
                },
                finale = new SkillEntry { jobDefName = "Summons_Thunderstorm", label = "终章·雷暴", target = TargetKind.Cell, effectRadius = 11f },
            };

            // 双姐妹 Seylune/Vaelith：FrostBind 点冰 → GlacierFall 落冰（共用 special 槽）→ IceNova 近身；终章 PolarNight（需姐妹在场）
            BossSkills sisterSkills(bool isLead)
            {
                return new BossSkills
                {
                    normal =
                    {
                        new SkillEntry { jobDefName = "Summons_FrostBind", label = "冰霜束缚", target = TargetKind.EnemyPawn, slot = CoolSlot.Special, maxRange = 20f },
                        new SkillEntry { jobDefName = "Summons_GlacierFall", label = "冰川坠落", target = TargetKind.Cell, slot = CoolSlot.Special, effectRadius = 4.5f },
                        new SkillEntry { direct = DirectAction.IceNova, label = "冰霜新星", target = TargetKind.Self, slot = CoolSlot.Nature },
                    },
                    finale = new SkillEntry { jobDefName = "Summons_PolarNight", label = "终章·极夜", target = TargetKind.Cell, effectRadius = 10f },
                    finaleIsPolarNight = true,
                };
            }
            table["MMT_SummonBoss_Seylune"] = sisterSkills(true);
            table["MMT_SummonBoss_Vaelith"] = sisterSkills(false);

            // 苍穹 Aeloth：Turbine 风压推 → WindBlade 风刃；终章 Tempest（SkyFlight 纯手动运载，跳过）
            table["MMT_SummonBoss_Aeloth"] = new BossSkills
            {
                normal =
                {
                    new SkillEntry { jobDefName = "Summons_Turbine", label = "涡流风压", target = TargetKind.Cell, slot = CoolSlot.Special, effectRadius = 5f },
                    new SkillEntry { jobDefName = "Summons_WindBlade", label = "风刃", target = TargetKind.EnemyPawn, slot = CoolSlot.Basic, maxRange = 26f },
                },
                finale = new SkillEntry { jobDefName = "Summons_Tempest", label = "终章·暴风", target = TargetKind.Cell, effectRadius = 11f },
            };
        }
    }
}
