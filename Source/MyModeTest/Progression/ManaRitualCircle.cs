using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MyModeTest
{
    // 魔核仪式魔法阵（2026-12-03 需求：魔核突破/亲和槽调谐改法阵仪式，设计见计划）：
    // 凭证（MMT_ClassToken）的两个用途不再即时生效，入口改派 ManaRitualCircleUtil 仪式作业——
    // 小人自动走到魔法阵中心，法阵双环旋转+呼吸发光，小人走原版飞行逻辑悬浮（「仪式升腾」hediff
    // 提供 MaxFlightTime stat → pawn.flight.StartFlying/ForceLand，起飞/降落 50 tick 曲线、飞行阴影
    // 与中断降落全走 Pawn_FlightTracker 原生状态机）+ 粒子环绕，
    // 时长结束才调用原有 DoBreakthrough/DoTune（成功才扣凭证，中断零损失）。
    // 阶带构件要求（MO 魔核 18 阶 = 6 阶带）：突破/调谐按目标阶位校验法阵固定槽位上的构件，
    // 槽位机制仿聚能发电机点火充能装置（EnergyConvergence.cs）：母建筑 comp props 存
    // 固定偏移 socketGroups，PlaceWorker_RitualSocket 限制构件只能安放在槽位格。
    // 渲染遵守硬约束：全部特效水平 quad（plane10），转速/呼吸用真实时间驱动（游戏倍速不鬼畜）。
    // MO 未安装：gizmo 不出现（入口侧既有静默逻辑），法阵可建但无仪式入口。

    /// <summary>仪式类型（job.count 携带）。</summary>
    public enum ManaRitualKind
    {
        /// <summary>魔核突破（升一阶）。</summary>
        Breakthrough = 0,
        /// <summary>亲和槽调谐（+1 槽）。</summary>
        Tune = 1,
        /// <summary>体术突破（炼体淬体上限 +1，与魔核突破同走法阵仪式/构件/凭证）。</summary>
        MartialBreakthrough = 2,
        /// <summary>武术学派槽调谐（武术专属额外槽 +1，与 MO 亲和槽调谐分别计数）。</summary>
        MartialTune = 3,
    }


    /// <summary>法阵固定槽位构件组：某种构件、解锁阶位、相对阵心的固定偏移槽位列表。</summary>
    public class RitualSocketGroup
    {
        /// <summary>构件 ThingDef defName。</summary>
        public string structureDefName;

        /// <summary>目标阶位达到该值起要求本组全部槽位就位（0=恒要求）。</summary>
        public int minStage;

        /// <summary>相对阵心的固定槽位偏移（法阵不可旋转，无需旋转变换）。</summary>
        public List<IntVec3> offsets;
    }

    /// <summary>魔法阵 comp 参数（视觉/时长/槽位全部 XML 可配，C# 只留兜底默认值）。</summary>
    public class CompProperties_ManaRitualCircle : CompProperties
    {
        /// <summary>呼吸光晕绘制尺寸（格）。</summary>
        public float glowSize = 4.2f;

        /// <summary>外环/内环绘制尺寸（格）。</summary>
        public float ringOuterSize = 4.4f;
        public float ringInnerSize = 3.2f;

        /// <summary>闲置/仪式中转速（度/秒，真实时间）。</summary>
        public float idleSpinDegPerSec = 6f;
        public float ritualSpinDegPerSec = 60f;

        /// <summary>呼吸周期（秒，真实时间）。</summary>
        public float breathPeriodSeconds = 4f;

        /// <summary>闲置/仪式中发光透明度上限。</summary>
        public float idleGlowAlpha = 0.22f;
        public float ritualGlowAlpha = 0.85f;

        /// <summary>发光颜色（ColorInt，XML 填 (r,g,b,a) 字节）。</summary>
        public ColorInt glowColor = new ColorInt(140, 115, 255, 0);

        /// <summary>突破/调谐仪式时长（tick）。</summary>
        public int breakthroughTicks = 360;
        public int tuneTicks = 240;

        /// <summary>仪式粒子 fleck defName（投掷基类，运行时染 glowColor）。</summary>
        public string particleFleckDefName = "MMT_Fleck_BuffSpark";

        /// <summary>仪式开始音效 defName。</summary>
        public string soundDefName = "MMT_Powerup";

        /// <summary>固定槽位构件组（阶带递增要求）。</summary>
        public List<RitualSocketGroup> socketGroups;

        public CompProperties_ManaRitualCircle()
        {
            compClass = typeof(CompManaRitualCircle);
        }
    }

    /// <summary>
    /// 魔法阵核心 Comp：固定槽位构件校验（250 tick 缓存）、双环旋转+呼吸发光自绘、
    /// 仪式活性心跳（job 每 tick 报到，衰减归零自动回落闲置，作业异常中断也能自愈，无需 scribe）。
    /// </summary>
    [StaticConstructorOnStartup]
    public class CompManaRitualCircle : ThingComp
    {
        private const string GlowTexPath = "Things/Building/Magic/MMT_ManaCircle_Glow";
        private const string RingOuterTexPath = "Things/Building/Magic/MMT_ManaCircle_RingOuter";
        private const string RingInnerTexPath = "Things/Building/Magic/MMT_ManaCircle_RingInner";

        /// <summary>仪式活性热度（job 每 tick 重置为 30，自然衰减）。</summary>
        private int ritualHeat;

        private Material glowMat;
        private Material ringOuterMat;
        private Material ringInnerMat;

        // 结构校验缓存：gizmo 高频刷新，250 tick 重扫一次（仿 CompEnergyIgnition）
        private bool cachedReady;
        private int cachedStage = -1;
        private int lastCheckTick = -9999;
        private string cachedReason = "";

        public CompProperties_ManaRitualCircle Props
        {
            get { return (CompProperties_ManaRitualCircle)props; }
        }

        /// <summary>仪式进行中（法阵特效拉满）。</summary>
        public bool RitualActive
        {
            get { return ritualHeat > 0; }
        }

        /// <summary>发光颜色（粒子染色用，alpha 固定 1）。</summary>
        public Color GlowColor
        {
            get
            {
                Color c = Props.glowColor.ToColor;
                c.a = 1f;
                return c;
            }
        }

        /// <summary>仪式作业每 tick 报到。</summary>
        public void NotifyRitualHeartbeat()
        {
            ritualHeat = 30;
        }

        public override void CompTick()
        {
            base.CompTick();
            if (ritualHeat > 0)
            {
                ritualHeat--;
            }
        }

        /// <summary>按目标阶位校验所有 minStage ≤ targetStage 的构件组槽位（带 250 tick 缓存）。</summary>
        public bool CheckStructureReqs(int targetStage, out string reason)
        {
            if (cachedStage == targetStage && Find.TickManager.TicksGame - lastCheckTick < 250)
            {
                reason = cachedReason;
                return cachedReady;
            }
            cachedStage = targetStage;
            lastCheckTick = Find.TickManager.TicksGame;
            cachedReady = CheckStructureNow(targetStage, out cachedReason);
            reason = cachedReason;
            return cachedReady;
        }

        /// <summary>按固定偏移逐格校验（仿 CompEnergyIgnition.CheckStructure）；缺哪个槽位报哪个。</summary>
        private bool CheckStructureNow(int targetStage, out string reason)
        {
            reason = null;
            Map map = parent.Map;
            if (map == null)
            {
                reason = "";
                return false;
            }
            List<RitualSocketGroup> groups = Props.socketGroups;
            if (groups == null)
            {
                return true;
            }
            for (int g = 0; g < groups.Count; g++)
            {
                RitualSocketGroup group = groups[g];
                if (group == null || group.minStage > targetStage || group.offsets == null)
                {
                    continue;
                }
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(group.structureDefName);
                for (int i = 0; i < group.offsets.Count; i++)
                {
                    IntVec3 cell = parent.Position + group.offsets[i];
                    if (!cell.InBounds(map))
                    {
                        reason = DirectionLabel(group.offsets[i]) + "槽位超出地图边界";
                        return false;
                    }
                    Building b = cell.GetFirstThing<Building>(map);
                    if (def != null && (b == null || b.def != def))
                    {
                        reason = DirectionLabel(group.offsets[i]) + "槽位缺少「" + def.label + "」";
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>槽位偏移 → 中文方位（东北角/北侧…）。</summary>
        private static string DirectionLabel(IntVec3 off)
        {
            string ns = off.z > 0 ? "北" : off.z < 0 ? "南" : "";
            string ew = off.x > 0 ? "东" : off.x < 0 ? "西" : "";
            if (ns.Length > 0 && ew.Length > 0)
            {
                return ns + ew + "角";
            }
            string dir = ns + ew;
            return dir.Length > 0 ? dir + "侧" : "中心";
        }

        /// <summary>逐次 DrawMesh 传色块（共享缓存材质直接改 color 会同帧互覆，必须用 MPB）。</summary>
        private static readonly MaterialPropertyBlock Mpb = new MaterialPropertyBlock();

        /// <summary>画一块水平特效面片（quad 保持水平遵守渲染硬约束，仅绕竖直轴旋转）。</summary>
        private static void DrawQuad(Material mat, Vector3 pos, float angleDeg, float size, Color color)
        {
            Mpb.SetColor(ShaderPropertyIDs.Color, color);
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(pos, Quaternion.Euler(0f, angleDeg, 0f), new Vector3(size, 1f, size)),
                mat, 0, null, 0, Mpb);
        }

        /// <summary>双环反向旋转 + 呼吸发光（真实时间驱动；水平 quad，遵守渲染硬约束）。</summary>
        public override void PostDraw()
        {
            base.PostDraw();
            Map map = parent.Map;
            if (map == null || map != Find.CurrentMap)
            {
                return;
            }
            EnsureMaterials();
            if (glowMat == null || ringOuterMat == null || ringInnerMat == null)
            {
                return;
            }
            float time = Time.realtimeSinceStartup;
            bool active = RitualActive;
            float breath = 0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 2f / Mathf.Max(0.5f, Props.breathPeriodSeconds));
            float alphaCap = active ? Props.ritualGlowAlpha : Props.idleGlowAlpha;
            Color glow = GlowColor;
            Vector3 center = parent.DrawPos;
            center.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.05f;

            // 呼吸光晕（最底层，整片柔光）
            DrawQuad(glowMat, center, 0f, Props.glowSize,
                new Color(glow.r, glow.g, glow.b, alphaCap * (0.6f + 0.4f * breath)));

            // 外环顺时针 / 内环逆时针
            float spin = active ? Props.ritualSpinDegPerSec : Props.idleSpinDegPerSec;
            float ringAlpha = alphaCap * (0.75f + 0.25f * breath);
            float outerAngle = (time * spin) % 360f;
            DrawQuad(ringOuterMat, center, outerAngle, Props.ringOuterSize, new Color(1f, 1f, 1f, ringAlpha));
            float innerAngle = (-time * spin * 1.6f) % 360f;
            Vector3 innerPos = center;
            innerPos.y += 0.05f;
            DrawQuad(ringInnerMat, innerPos, innerAngle, Props.ringInnerSize, new Color(1f, 1f, 1f, ringAlpha));

            // 仪式中头顶高亮脉冲（MoteOverhead 层，盖过小人，增强仪式感）
            if (active)
            {
                Vector3 top = center;
                top.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                DrawQuad(glowMat, top, 0f, Props.ringInnerSize * 0.7f,
                    new Color(glow.r, glow.g, glow.b, Props.ritualGlowAlpha * 0.45f * (0.5f + 0.5f * breath)));
            }
        }

        private void EnsureMaterials()
        {
            if (glowMat == null)
            {
                glowMat = MaterialPool.MatFrom(GlowTexPath, ShaderDatabase.Transparent, Color.white);
            }
            if (ringOuterMat == null)
            {
                ringOuterMat = MaterialPool.MatFrom(RingOuterTexPath, ShaderDatabase.Transparent, Color.white);
            }
            if (ringInnerMat == null)
            {
                ringInnerMat = MaterialPool.MatFrom(RingInnerTexPath, ShaderDatabase.Transparent, Color.white);
            }
        }

        public override string CompInspectStringExtra()
        {
            List<RitualSocketGroup> groups = Props.socketGroups;
            if (groups == null || groups.Count == 0 || parent.Map == null)
            {
                return null;
            }
            StringBuilder sb = new StringBuilder();
            for (int g = 0; g < groups.Count; g++)
            {
                RitualSocketGroup group = groups[g];
                if (group == null || group.offsets == null || group.offsets.Count == 0)
                {
                    continue;
                }
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(group.structureDefName);
                string label = def != null ? def.label : group.structureDefName;
                int present = 0;
                for (int i = 0; i < group.offsets.Count; i++)
                {
                    Building b = (parent.Position + group.offsets[i]).GetFirstThing<Building>(parent.Map);
                    if (def != null && b != null && b.def == def)
                    {
                        present++;
                    }
                }
                if (sb.Length > 0)
                {
                    sb.AppendLine();
                }
                sb.Append(label).Append(": ").Append(present).Append('/').Append(group.offsets.Count)
                    .Append("（目标阶位 ").Append(group.minStage).Append(" 起需要）");
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// 法阵构件放置限制（仿 PlaceWorker_IgnitionCharger）：只允许放在某座魔法阵（本体/框架/蓝图）
    /// 对应构件组的固定槽位格；拖动幽灵时高亮该组全部槽位并画槽位到阵心的连线。
    /// </summary>
    public class PlaceWorker_RitualSocket : PlaceWorker
    {
        /// <summary>构件 defName → (法阵 def, 所属槽位组)，懒加载缓存。</summary>
        private static List<KeyValuePair<ThingDef, RitualSocketGroup>> circleTable;

        private static void EnsureTable()
        {
            if (circleTable != null)
            {
                return;
            }
            circleTable = new List<KeyValuePair<ThingDef, RitualSocketGroup>>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                CompProperties_ManaRitualCircle props = def.GetCompProperties<CompProperties_ManaRitualCircle>();
                if (props?.socketGroups == null)
                {
                    continue;
                }
                foreach (RitualSocketGroup group in props.socketGroups)
                {
                    if (group != null)
                    {
                        circleTable.Add(new KeyValuePair<ThingDef, RitualSocketGroup>(def, group));
                    }
                }
            }
        }

        /// <summary>loc 若是某法阵（本体/框架/蓝图）的、且属于 structureDef 组的槽位格，返回该法阵实例。</summary>
        public static Thing FindCircleForCell(ThingDef structureDef, IntVec3 loc, Map map, out RitualSocketGroup group)
        {
            group = null;
            if (map == null)
            {
                return null;
            }
            EnsureTable();
            for (int i = 0; i < circleTable.Count; i++)
            {
                RitualSocketGroup g = circleTable[i].Value;
                if (g.structureDefName != structureDef.defName || g.offsets == null)
                {
                    continue;
                }
                ThingDef circleDef = circleTable[i].Key;
                for (int j = 0; j < g.offsets.Count; j++)
                {
                    IntVec3 center = loc - g.offsets[j];
                    if (!center.InBounds(map))
                    {
                        continue;
                    }
                    List<Thing> things = center.GetThingList(map);
                    for (int k = 0; k < things.Count; k++)
                    {
                        Thing t = things[k];
                        // 建成本体 / 建造框架 / 蓝图都算，方便先摆法阵蓝图再排构件
                        if (t.def == circleDef || t.def.entityDefToBuild == circleDef)
                        {
                            group = g;
                            return t;
                        }
                    }
                }
            }
            return null;
        }

        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (FindCircleForCell((ThingDef)checkingDef, loc, map, out _) == null)
            {
                return "「" + checkingDef.label + "」只能安放在魔法阵周围的指定槽位（先建造魔法阵，拖动时青色高亮即槽位）";
            }
            return true;
        }

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing ghostThing = null)
        {
            Thing circle = FindCircleForCell(def, center, Find.CurrentMap, out RitualSocketGroup group);
            if (circle == null || group == null)
            {
                return;
            }
            GenDraw.DrawFieldEdges(group.offsets.Select(o => circle.Position + o).ToList(), Color.cyan);
            Vector3 circleCenter = circle.Position.ToVector3ShiftedWithAltitude(AltitudeLayer.MetaOverlays);
            foreach (IntVec3 off in group.offsets)
            {
                Vector3 slot = (circle.Position + off).ToVector3ShiftedWithAltitude(AltitudeLayer.MetaOverlays);
                GenDraw.DrawLineBetween(slot, circleCenter, SimpleColor.Cyan);
            }
        }
    }

    /// <summary>仪式入口工具：为凭证两种用途挑选可用法阵并派发仪式作业。</summary>
    public static class ManaRitualCircleUtil
    {
        private static ThingDef circleDef;
        private static JobDef ritualJobDef;

        private static ThingDef CircleDef
        {
            get
            {
                if (circleDef == null)
                {
                    circleDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_ManaCircle");
                }
                return circleDef;
            }
        }


        /// <summary>仪式中文短名（弹消息与 UI 共用）。</summary>
        public static string RitualKindLabel(ManaRitualKind kind)
        {
            switch (kind)
            {
                case ManaRitualKind.Breakthrough: return "魔核突破";
                case ManaRitualKind.MartialBreakthrough: return "体术突破";
                case ManaRitualKind.MartialTune: return "武术槽调谐";
                default: return "亲和槽调谐";
            }
        }

        /// <summary>pawn 当前能否开始一场仪式（gizmo Disable 判定用，无副作用）。</summary>
        public static bool CanStartRitual(Pawn pawn, ManaRitualKind kind, out string reason)
        {
            return FindBestCircle(pawn, kind, out reason) != null;
        }

        /// <summary>找最近可用法阵：可达 + 未被占用 + 目标阶位的槽位构件就位。</summary>
        private static Building FindBestCircle(Pawn pawn, ManaRitualKind kind, out string reason)
        {
            reason = null;
            if (!ManaOdysseyBridge.Available)
            {
                reason = "需要安装 Mana Odyssey";
                return null;
            }
            if (pawn?.Map == null)
            {
                return null;
            }
            Map map = pawn.Map;
            ThingDef def = CircleDef;
            if (def == null)
            {
                reason = "魔法阵定义缺失";
                return null;
            }
            List<Thing> circles = map.listerThings.ThingsOfDef(def);
            if (circles == null || circles.Count == 0)
            {
                reason = "需要先建造「魔法阵」（建筑分类 MMT 魔法）";
                return null;
            }
            // 突破按目标阶（当前阶+1）校验，调谐按当前阶
            int targetStage = kind == ManaRitualKind.MartialBreakthrough
                ? MartialBridge.MartialStageCap(pawn) + 1
                : ManaOdysseyBridge.Stage(pawn) + (kind == ManaRitualKind.Breakthrough ? 1 : 0);
            Building best = null;
            float bestDist = float.MaxValue;
            string firstReason = null;
            for (int i = 0; i < circles.Count; i++)
            {
                Building b = circles[i] as Building;
                CompManaRitualCircle comp = b != null ? b.GetComp<CompManaRitualCircle>() : null;
                if (comp == null || b.IsForbidden(pawn))
                {
                    continue;
                }
                if (!pawn.CanReach(b, PathEndMode.OnCell, Danger.Deadly))
                {
                    firstReason = firstReason ?? "没有可到达的魔法阵（路径不通）";
                    continue;
                }
                if (map.reservationManager.IsReserved(b))
                {
                    firstReason = firstReason ?? "魔法阵正被另一场仪式占用";
                    continue;
                }
                if (!comp.CheckStructureReqs(targetStage, out string miss))
                {
                    firstReason = firstReason ?? "魔法阵构件不齐：" + miss;
                    continue;
                }
                float d = (pawn.Position - b.Position).LengthHorizontalSquared;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = b;
                }
            }
            if (best == null)
            {
                reason = firstReason ?? "没有可用的魔法阵";
            }
            return best;
        }

        /// <summary>发起仪式：校验 → 派发作业（job.count 携带用途）。失败弹中文原因。</summary>
        public static bool TryStartRitual(Pawn pawn, ManaRitualKind kind)
        {
            Building circle = FindBestCircle(pawn, kind, out string reason);
            if (circle == null)
            {
                Messages.Message("无法举行仪式：" + reason, pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (ritualJobDef == null)
            {
                ritualJobDef = DefDatabase<JobDef>.GetNamedSilentFail("MMT_ManaCircleRitual");
            }
            if (ritualJobDef == null)
            {
                Messages.Message("仪式作业定义缺失", pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            Job job = JobMaker.MakeJob(ritualJobDef, circle);
            job.count = (int)kind;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            Messages.Message(pawn.LabelShort + " 前往魔法阵举行" + RitualKindLabel(kind) + "仪式",
                new LookTargets(circle), MessageTypeDefOf.NeutralEvent, false);
            return true;
        }
    }

    /// <summary>
    /// 仪式作业：走到法阵中心格 → 仪式 toil（挂浮空 hediff + 法阵心跳 + 粒子 + 音效）→
    /// 结束时按用途调用原 DoBreakthrough/DoTune（成功才扣凭证）。任何中断路径都经
    /// FinishAction 移除浮空 hediff，不留残态。
    /// </summary>
    public class JobDriver_ManaCircleRitual : JobDriver
    {
        private static HediffDef floatingHediff;
        private static FleckDef particleFleck;

        private Building Circle
        {
            get { return job.GetTarget(TargetIndex.A).Thing as Building; }
        }

        private CompManaRitualCircle Comp
        {
            get
            {
                Building c = Circle;
                return c != null ? c.GetComp<CompManaRitualCircle>() : null;
            }
        }

        private ManaRitualKind Kind
        {
            get { return (ManaRitualKind)job.count; }
        }

        private static HediffDef FloatingHediff
        {
            get
            {
                if (floatingHediff == null)
                {
                    floatingHediff = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_Hediff_ManaRitualFloating");
                }
                return floatingHediff;
            }
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            // 法阵 passability=Standable，中心格可站
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.OnCell);

            // 挪到阵心：实测对 3×3 建筑 GotoThing(OnCell) 会把整个占地当终点区域，
            // 小人停在最先走到的盘面格（偏一边）；这里再按格子目标精确走到中心格，
            // 保证浮空时人在法阵正中央。中心格被占/不通就保持原格（仍在盘面上），
            // 不启动路径即可，PatherArrival 会在下一 tick 直接放行
            Toil goCenter = ToilMaker.MakeToil("ManaCircleRitualGoCenter");
            goCenter.initAction = delegate
            {
                Building c = Circle;
                if (c == null || pawn.Position == c.Position) return;
                if (!pawn.Map.reachability.CanReach(pawn.Position, c.Position, PathEndMode.OnCell,
                        TraverseParms.For(pawn))) return;
                pawn.pather.StartPath(c.Position, PathEndMode.OnCell);
            };
            goCenter.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return goCenter;

            // 到位校验：确认真的站上法阵（3×3 占地内都算，整个盘面都是仪式区域，实测寻路
            // 未必精确落在阵心格），否则终止作业（可重试），不放任法阵外的错位仪式；
            // 失败消息带实际坐标便于排查
            Toil atCenter = ToilMaker.MakeToil("ManaCircleRitualAtCenter");
            atCenter.initAction = delegate
            {
                Building c = Circle;
                if (c == null || !c.OccupiedRect().Contains(pawn.Position))
                {
                    Messages.Message("未能走上魔法阵，仪式取消（小人 " + pawn.Position + " / 法阵 "
                        + (c != null ? c.Position.ToString() : "null") + "，盘面被挡住或路径不通）",
                        new LookTargets(pawn), MessageTypeDefOf.RejectInput, false);
                    pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
                }
            };
            atCenter.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return atCenter;

            CompManaRitualCircle comp = Comp;
            int duration = (Kind == ManaRitualKind.Tune || Kind == ManaRitualKind.MartialTune)
                ? (comp != null ? comp.Props.tuneTicks : 240)
                : (comp != null ? comp.Props.breakthroughTicks : 360);
            int startTick = Find.TickManager.TicksGame;

            Toil ritual = ToilMaker.MakeToil("ManaCircleRitual");
            ritual.initAction = delegate
            {
                startTick = Find.TickManager.TicksGame;
                HediffDef hd = FloatingHediff;
                if (hd != null)
                {
                    // hediff 提供 MaxFlightTime stat（人类基础值 0），挂上后才能起飞
                    pawn.health.AddHediff(hd);
                }
                // 原版飞行逻辑（Pawn_FlightTracker）：50 tick 起飞曲线悬浮，仪式结束 ForceLand 降落；
                // 不能飞（突变禁飞/飞行冷却）时静默跳过，粒子特效仍在
                if (pawn.flight != null && pawn.flight.CanFlyNow)
                {
                    pawn.flight.StartFlying();
                }
                SoundDef sd = DefDatabase<SoundDef>.GetNamedSilentFail(
                    comp != null ? comp.Props.soundDefName : "MMT_Powerup");
                if (sd != null)
                {
                    sd.PlayOneShot(new TargetInfo(pawn.Position, pawn.Map));
                }
            };
            ritual.tickAction = delegate
            {
                if (comp != null)
                {
                    comp.NotifyRitualHeartbeat();
                }
                if (pawn.IsHashIntervalTick(4))
                {
                    SpawnRitualParticles(comp);
                }
            };
            ritual.defaultCompleteMode = ToilCompleteMode.Delay;
            ritual.defaultDuration = duration;
            ritual.WithProgressBar(TargetIndex.A,
                () => Mathf.Clamp01((float)(Find.TickManager.TicksGame - startTick) / duration));
            ritual.AddFinishAction(delegate { RemoveFloating(pawn); });
            ritual.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            ritual.socialMode = RandomSocialMode.Off;
            yield return ritual;

            Toil finish = ToilMaker.MakeToil("ManaCircleRitualFinish");
            finish.initAction = delegate
            {
                RemoveFloating(pawn);
                PerformRitual(pawn, Kind);
            };
            finish.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return finish;
        }

        /// <summary>仪式粒子：阵心随机位置起小光点，上飘+自旋，染法阵辉光色（复用 SkillBuffFX 抛法）。</summary>
        private void SpawnRitualParticles(CompManaRitualCircle comp)
        {
            Map map = pawn.Map;
            if (map == null || map != Find.CurrentMap)
            {
                return;
            }
            if (particleFleck == null)
            {
                particleFleck = DefDatabase<FleckDef>.GetNamedSilentFail(
                    comp != null ? comp.Props.particleFleckDefName : "MMT_Fleck_BuffSpark");
            }
            if (particleFleck == null)
            {
                return;
            }
            Color tint = comp != null ? comp.GlowColor : new Color(0.55f, 0.45f, 1f);
            Vector3 basePos = pawn.DrawPos;
            basePos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            for (int i = 0; i < 2; i++)
            {
                Vector3 pos = basePos + new Vector3(Rand.Range(-0.8f, 0.8f), 0f, Rand.Range(-0.8f, 0.8f));
                FleckCreationData data = FleckMaker.GetDataStatic(pos, map, particleFleck, Rand.Range(0.3f, 0.55f));
                data.velocity = new Vector3(Rand.Range(-0.1f, 0.1f), 0f, Rand.Range(0.35f, 0.6f));
                data.rotationRate = Rand.Range(-60f, 60f);
                data.instanceColor = tint;
                map.flecks.CreateFleck(data);
            }
        }

        /// <summary>移除浮空 hediff + 原版降落（全部结束/中断路径的兜底）。
        /// 注意顺序：先 ForceLand 再摘 hediff，否则 MaxFlightTime stat 消失后 CanEverFly 变 false，
        /// 原版 FlightTick 的降落状态机不受影响但保险起见仍先降落。</summary>
        private static void RemoveFloating(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            if (pawn.flight != null && pawn.flight.Flying)
            {
                pawn.flight.ForceLand();
            }
            HediffDef hd = FloatingHediff;
            if (hd == null || pawn.health == null)
            {
                return;
            }
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(hd);
            if (h != null)
            {
                pawn.health.RemoveHediff(h);
            }
        }

        /// <summary>仪式结算：按用途与当前阶位/额外槽算出所需凭证档位，找背包对应凭证调 comp（缺失/条件变化弹消息且不扣凭证）。</summary>
        private static void PerformRitual(Pawn pawn, ManaRitualKind kind)
        {
            if (pawn?.inventory == null)
            {
                return;
            }
            int grade;
            switch (kind)
            {
                case ManaRitualKind.Breakthrough:
                    grade = ManaTokenTiers.BreakthroughGrade(ManaOdysseyBridge.Stage(pawn));
                    break;
                case ManaRitualKind.MartialBreakthrough:
                    grade = ManaTokenTiers.BreakthroughGrade(MartialBridge.MartialStageCap(pawn));
                    break;
                case ManaRitualKind.MartialTune:
                    grade = ManaTokenTiers.TuneGrade(MartialBridge.MartialExtraSlots(pawn));
                    break;
                default:
                    grade = ManaTokenTiers.TuneGrade(ManaOdysseyBridge.ExtraSlots(pawn));
                    break;
            }
            Thing token = ManaTokenTiers.FindTokenInInventory(pawn, grade);
            if (token == null)
            {
                Messages.Message(ManaRitualCircleUtil.RitualKindLabel(kind) + "仪式结束，但背包中缺少 " + ManaTokenTiers.LabelForGrade(grade)
                    + "，未扣除任何凭证。", pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ThingWithComps twc = token as ThingWithComps;
            if (kind == ManaRitualKind.Breakthrough)
            {
                twc?.TryGetComp<CompManaBreakthrough>()?.DoBreakthrough(pawn, token);
            }
            else if (kind == ManaRitualKind.MartialBreakthrough)
            {
                twc?.TryGetComp<CompManaBreakthrough>()?.DoMartialBreakthrough(pawn, token);
            }
            else if (kind == ManaRitualKind.MartialTune)
            {
                twc?.TryGetComp<CompManaSlotTune>()?.DoMartialTune(pawn, token);
            }
            else
            {
                twc?.TryGetComp<CompManaSlotTune>()?.DoTune(pawn, token);
            }
        }
    }

}
