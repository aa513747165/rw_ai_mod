using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 钢铁环垒导弹视觉参数（出井先垂直上升再巡航）。视觉量全走 XML，C# 只留兜底默认。
    /// </summary>
    public class DefModExtension_FortressMissile : DefModExtension
    {
        /// <summary>出井垂直上升段时长（tick）。</summary>
        public int riseTicks = 45;
        /// <summary>上升段视觉高度（格，以屏幕北向偏移表达——1.7 正交俯视下竖直 quad 不渲染）。</summary>
        public float riseHeightCells = 5.5f;
        /// <summary>上升段尾烟间隔（tick）。</summary>
        public int smokeIntervalTicks = 3;
        /// <summary>尾烟尺寸。</summary>
        public float smokeSize = 1.5f;
    }

    /// <summary>
    /// 钢铁环垒战术导弹：出井先垂直上升（弹体停在发射井上方爬高 + 尾烟/火光），
    /// 随后转入迫击炮式高空巡航（flyOverhead 不可拦截，原版抛物线弧高 + 地面投影），落点范围爆炸。
    /// 实现要点：Launch 后在 ticksToImpact 上额外叠加 riseTicks——DistanceCoveredFraction 被
    /// clamp01 压成 0，弹体自然"停在原点"完成上升段，无需改写原版位移逻辑；上升段绘制走
    /// DrawAt 重写（沿世界 +Z 偏移表达升高），巡航段回落到原版 DrawAt（arcHeightFactor 弧高 + 阴影）。
    /// </summary>
    public class Projectile_FortressMissile : Projectile_Explosive
    {
        private DefModExtension_FortressMissile ext;
        private int riseTicksTotal;
        private int smokeAccum;

        private DefModExtension_FortressMissile Ext =>
            ext ?? (ext = def.GetModExtension<DefModExtension_FortressMissile>() ?? new DefModExtension_FortressMissile());

        /// <summary>上升段剩余 tick（&gt;0 表示仍在爬升）。</summary>
        private float RiseRemaining => ticksToImpact - StartingTicksToImpact;

        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
            riseTicksTotal = Mathf.Max(0, Ext.riseTicks);
            ticksToImpact += riseTicksTotal;
            lifetime += riseTicksTotal;
            if (Map != null)
            {
                // 出井瞬间：井口尘爆 + 点火光
                Vector3 p = origin;
                p.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                for (int i = 0; i < 3; i++)
                {
                    FleckMaker.ThrowDustPuffThick(p + Gen.RandomHorizontalVector(0.4f), Map, Rand.Range(1.4f, 2.2f),
                        new Color(0.75f, 0.7f, 0.62f));
                }
                FleckMaker.ThrowFireGlow(p, Map, 1.6f);
            }
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (landed || Map == null || RiseRemaining <= 0f)
            {
                return;
            }
            // 上升段：井口持续喷尾烟与尾焰
            smokeAccum += delta;
            if (smokeAccum >= Mathf.Max(1, Ext.smokeIntervalTicks))
            {
                smokeAccum = 0;
                Vector3 p = origin;
                p.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                FleckMaker.ThrowSmoke(p + Gen.RandomHorizontalVector(0.25f), Map, Ext.smokeSize);
                FleckMaker.ThrowFireGlow(p + Gen.RandomHorizontalVector(0.15f), Map, 0.9f);
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            float riseRemain = RiseRemaining;
            if (riseRemain <= 0f || riseTicksTotal <= 0)
            {
                // 巡航段：原版绘制（arcHeightFactor 抛物线弧高 + shadowSize 地面投影）
                base.DrawAt(drawLoc, flip);
                return;
            }
            // 上升段：弹体沿世界 +Z（=屏幕上）偏移表达"爬高"，贴图平躺（竖直 quad 不渲染）
            float t = 1f - Mathf.Clamp01(riseRemain / riseTicksTotal);
            float height = t * Ext.riseHeightCells;
            Vector3 pos = drawLoc + new Vector3(0f, 0f, height);
            Quaternion rot = ExactRotation;
            if (def.projectile.useGraphicClass)
            {
                Graphic.Draw(pos, Rotation, this, rot.eulerAngles.y);
            }
            else
            {
                Graphics.DrawMesh(MeshPool.GridPlane(def.graphicData.drawSize), pos, rot, DrawMat, 0);
            }
            Comps_PostDraw();
        }
    }

    /// <summary>
    /// 钢铁环垒激光弹视觉参数（光束贴图/宽度/颜色）。视觉量全走 XML，C# 只留兜底默认。
    /// </summary>
    public class DefModExtension_FortressLaser : DefModExtension
    {
        /// <summary>光束贴图（从发射口拉到弹头的连续光束）。</summary>
        public string beamTexPath = "Things/Mote/MMT_SkillBeam";
        /// <summary>光束宽度（格）。</summary>
        public float beamWidth = 0.34f;
        /// <summary>光束颜色。</summary>
        public Color beamColor = new Color(0.4f, 0.9f, 1f, 0.85f);
    }

    /// <summary>
    /// 钢铁环垒激光弹：伤害结算沿用 Bullet（Burn 单发），绘制改为"发射口→弹头"的连续光束
    /// （MeshPool.plane10 水平拉伸 quad，宽度呼吸脉冲）+ 原版 LaserRay 弹芯头部，
    /// 读上去是一道激光而不是一颗子弹。命中时补一个电光闪。
    /// </summary>
    public class Projectile_FortressLaser : Bullet
    {
        private DefModExtension_FortressLaser ext;
        private Material beamMat;

        private DefModExtension_FortressLaser Ext =>
            ext ?? (ext = def.GetModExtension<DefModExtension_FortressLaser>() ?? new DefModExtension_FortressLaser());

        private Material BeamMat
        {
            get
            {
                if (beamMat == null)
                {
                    beamMat = MaterialPool.MatFrom(Ext.beamTexPath, ShaderDatabase.TransparentPostLight, Ext.beamColor);
                }
                return beamMat;
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            // 弹芯亮点（原版绘制）
            base.DrawAt(drawLoc, flip);

            Vector3 head = drawLoc;
            Vector3 tail = origin;
            tail.y = head.y;
            Vector3 d = head - tail;
            d.y = 0f;
            float len = d.magnitude;
            if (len < 0.15f)
            {
                return;
            }
            DefModExtension_FortressLaser ex = Ext;
            float pulse = 1f + 0.12f * Mathf.Sin(Find.TickManager.TicksGame * 0.9f);
            Quaternion rot = Quaternion.AngleAxis(d.AngleFlat(), Vector3.up);
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(tail + d * 0.5f, rot, new Vector3(ex.beamWidth * pulse, 1f, len)),
                BeamMat, 0, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Vector3 pos = ExactPosition;
            base.Impact(hitThing, blockedByShield);
            if (map != null && !map.Disposed)
            {
                FleckMaker.ThrowLightningGlow(pos, map, 1.1f);
            }
        }
    }
}
