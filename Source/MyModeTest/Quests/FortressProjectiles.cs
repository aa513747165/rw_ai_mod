using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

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
        /// <summary>巡航段尾迹烟间隔（tick，沿弹道拖出完整轨迹）。</summary>
        public int cruiseSmokeIntervalTicks = 5;
        /// <summary>巡航段尾迹烟尺寸。</summary>
        public float cruiseSmokeSize = 0.6f;
        /// <summary>巡航段抛物线高度（格）。弹道曲线 h(f)=(1-f)·(riseHeight+4·本值·f)，
        /// 顶点 ≈ riseHeight + 本值（中段附近），过顶点后加速下落。</summary>
        public float cruiseArcHeightCells = 9f;
        /// <summary>弹体俯仰透视缩短的最大角度（度）。沿弹道切线俯仰，clamp 防竖直 quad 退化不渲染。</summary>
        public float maxPitchDeg = 70f;
    }

    /// <summary>
    /// 钢铁环垒战术导弹：出井先垂直上升（机头朝屏幕北爬高 + 尾烟/火光），
    /// 随后转入迫击炮式高空巡航（flyOverhead 不可拦截，抛物线弧高 + 上升余高 (1-f)^2 衰减拼成
    /// 一条连续弹道），落点范围爆炸。
    /// 实现要点：Launch 后在 ticksToImpact 上额外叠加 riseTicks——DistanceCoveredFraction 被
    /// clamp01 压成 0，弹体自然"停在原点"完成上升段，无需改写原版位移逻辑。
    /// 绘制全段自绘（不走 base.DrawAt，def.projectile.arcHeightFactor 因此不生效，弧高走扩展字段）：
    /// 上升段沿世界 +Z（=屏幕上）偏移表达爬高、机头朝北，末段 Slerp 转向巡航姿态；
    /// 巡航段是一条过顶点加速下落的抛物线 h(f)=(1-f)·(R+4A·f)（f=巡航进度，R=上升高，A=巡航弧高），
    /// 与上升段顶点连续；弹体再按弹道切线俯仰（clamp maxPitchDeg 防竖直 quad 退化），
    /// 并补画与高度联动的地面投影（原版 DrawShadow 是 private，按同一公式自绘）。
    /// def 需挂 seeThroughFog + drawOffscreen：1.7 动态绘制剔除按雾格/视口裁剪弹体，
    /// 不挂会导致弹体飞过迷雾或发射井出屏后整段消失（本弹 40 格射程必然踩中）。
    /// </summary>
    [StaticConstructorOnStartup]
    public class Projectile_FortressMissile : Projectile_Explosive
    {
        private DefModExtension_FortressMissile ext;
        private int riseTicksTotal;
        private int smokeAccum;
        private int cruiseSmokeAccum;
        /// <summary>Launch 时缓存的水平射程（格），用于弹道切线俯仰角。</summary>
        private float horizDist = 1f;
        private static Material shadowMat;

        private DefModExtension_FortressMissile Ext =>
            ext ?? (ext = def.GetModExtension<DefModExtension_FortressMissile>() ?? new DefModExtension_FortressMissile());

        /// <summary>上升段剩余 tick（&gt;0 表示仍在爬升）。</summary>
        private float RiseRemaining => ticksToImpact - StartingTicksToImpact;

        /// <summary>巡航抛物线视觉高度（格，屏幕北向偏移量）。
        /// h(f)=(1-f)·(R+4A·f)：f=0 接续上升顶点 R，中段过顶点后加速下落至 0。</summary>
        private float CruiseHeight(float f) => (1f - f) * (Ext.riseHeightCells + 4f * Ext.cruiseArcHeightCells * f);

        /// <summary>巡航抛物线高度对 f 的导数（切线斜率分子）= 4A − R − 8A·f。</summary>
        private float CruiseHeightDeriv(float f) =>
            4f * Ext.cruiseArcHeightCells - Ext.riseHeightCells - 8f * Ext.cruiseArcHeightCells * f;

        /// <summary>当前视觉高度（格，屏幕北向偏移量）。</summary>
        private float CurrentVisualHeight => CruiseHeight(DistanceCoveredFractionArc);

        /// <summary>按巡航进度 f 的弹道切线求俯仰角（度，爬升正/俯冲负，clamp 防竖直 quad 退化不渲染）。</summary>
        private float CruisePitchDeg(float f) => Mathf.Clamp(
            Mathf.Atan2(CruiseHeightDeriv(f), horizDist) * Mathf.Rad2Deg, -Ext.maxPitchDeg, Ext.maxPitchDeg);

        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
            riseTicksTotal = Mathf.Max(0, Ext.riseTicks);
            ticksToImpact += riseTicksTotal;
            lifetime += riseTicksTotal;
            // 缓存水平射程（弹道切线俯仰角用）
            horizDist = Mathf.Max(0.01f, (destination - origin).Yto0().magnitude);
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
            if (landed || Map == null)
            {
                return;
            }
            if (RiseRemaining > 0f)
            {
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
                return;
            }
            // 巡航段：沿弹道拖细尾迹，读得出完整轨迹
            cruiseSmokeAccum += delta;
            if (cruiseSmokeAccum >= Mathf.Max(1, Ext.cruiseSmokeIntervalTicks))
            {
                cruiseSmokeAccum = 0;
                Vector3 p = ExactPosition + new Vector3(0f, 0f, CurrentVisualHeight);
                p.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                FleckMaker.ThrowSmoke(p, Map, Ext.cruiseSmokeSize);
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            float riseRemain = RiseRemaining;
            if (riseRemain > 0f && riseTicksTotal > 0)
            {
                // 上升段：弹体沿世界 +Z（=屏幕上）偏移表达"爬高"，机头朝屏幕北（贴图平躺，竖直 quad 不渲染）；
                // 末 30% Slerp 转向巡航初态（航向+起爬俯仰），避免进巡航瞬间姿态跳变
                float t = 1f - Mathf.Clamp01(riseRemain / riseTicksTotal);
                float height = t * Ext.riseHeightCells;
                Vector3 pos = drawLoc + new Vector3(0f, 0f, height);
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, t));
                Quaternion cruiseStartRot = ExactRotation * Quaternion.AngleAxis(-CruisePitchDeg(0f), Vector3.right);
                Quaternion rot = Quaternion.Slerp(Quaternion.identity, cruiseStartRot, blend);
                DrawMissileShadow(drawLoc, height);
                DrawBody(pos, rot);
                return;
            }
            // 巡航段：抛物线 h(f)（与上升顶点连续），姿态 = 航向 + 弹道切线俯仰
            float f = DistanceCoveredFractionArc;
            float h = CruiseHeight(f);
            Vector3 cruisePos = drawLoc + new Vector3(0f, 0f, h);
            Quaternion cruiseRot = ExactRotation * Quaternion.AngleAxis(-CruisePitchDeg(f), Vector3.right);
            DrawMissileShadow(drawLoc, h);
            DrawBody(cruisePos, cruiseRot);
        }

        /// <summary>画弹体本体（与原版 DrawAt 相同的 useGraphicClass 分支）。</summary>
        private void DrawBody(Vector3 pos, Quaternion rot)
        {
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

        /// <summary>画地面投影（原版 Projectile.DrawShadow 是 private，按同一公式自绘：尺寸随高度 1→0.6 收缩；
        /// lerp 参数须 clamp——原版弧高不过 1 格外推不出负数，本弹抛物线顶点十几格，不 clamp 阴影会变负尺寸）。</summary>
        private void DrawMissileShadow(Vector3 drawLoc, float height)
        {
            if (def.projectile.shadowSize <= 0f)
            {
                return;
            }
            if (shadowMat == null)
            {
                shadowMat = MaterialPool.MatFrom("Things/Skyfaller/SkyfallerShadowCircle", ShaderDatabase.Transparent);
            }
            float s = def.projectile.shadowSize * Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(height));
            Vector3 pos = drawLoc + new Vector3(0f, -0.01f, 0f);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(s, 1f, s)), shadowMat, 0);
        }
    }

    /// <summary>
    /// 钢铁环垒激光弹视觉参数（光束贴图/宽度/颜色/持续音效）。视觉量全走 XML，C# 只留兜底默认。
    /// </summary>
    public class DefModExtension_FortressLaser : DefModExtension
    {
        /// <summary>光束贴图（从发射口拉到弹头的连续光束）。</summary>
        public string beamTexPath = "Things/Mote/MMT_SkillBeam";
        /// <summary>光束宽度（格）。</summary>
        public float beamWidth = 0.34f;
        /// <summary>光束颜色。</summary>
        public Color beamColor = new Color(0.4f, 0.9f, 1f, 0.85f);
        /// <summary>持续光束循环音效 defName（sustain 型 SoundDef；任一激光弹存活期间维持，空=无声）。</summary>
        public string loopSoundDefName = "OrbitalBeam";
        /// <summary>命中电光闪概率（高频连射时稀释闪光数量）。</summary>
        public float impactFlashChance = 0.15f;
    }

    /// <summary>
    /// 钢铁环垒激光弹：伤害结算沿用 Bullet（Burn 单发），绘制改为"发射口→弹头"的连续光束
    /// （MeshPool.plane10 水平拉伸 quad，宽度呼吸脉冲）+ 原版 LaserRay 弹芯头部。
    /// 配合高频 burst（每 2 tick 一发高速弹）多弹光束重叠读成一道持续激光。
    /// 持续音效：全图存活激光弹引用计数，&gt;0 时维持一个 sustain 循环音（默认 OrbitalBeam）。
    /// </summary>
    public class Projectile_FortressLaser : Bullet
    {
        /// <summary>每地图激光音效状态（引用计数 + sustainer）。</summary>
        private class BeamSoundState
        {
            public int refs;
            public Sustainer sustainer;
        }

        private static readonly System.Collections.Generic.Dictionary<int, BeamSoundState> beamSounds =
            new System.Collections.Generic.Dictionary<int, BeamSoundState>();

        private DefModExtension_FortressLaser ext;
        private Material beamMat;
        /// <summary>本弹注册音效的地图（Destroy 时地图已置空，须缓存）。</summary>
        private Map soundMap;

        private DefModExtension_FortressLaser Ext =>
            ext ?? (ext = def.GetModExtension<DefModExtension_FortressLaser>() ?? new DefModExtension_FortressLaser());

        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget,
            ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
        {
            base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
            // 持续音效引用计数 +1（0→1 时起 sustain 循环音，挂在发射者位置）
            if (Map != null && !Ext.loopSoundDefName.NullOrEmpty())
            {
                soundMap = Map;
                int key = soundMap.Index;
                if (!beamSounds.TryGetValue(key, out BeamSoundState st))
                {
                    st = new BeamSoundState();
                    beamSounds[key] = st;
                }
                st.refs++;
                if (st.sustainer == null || st.sustainer.Ended)
                {
                    SoundDef sd = DefDatabase<SoundDef>.GetNamedSilentFail(Ext.loopSoundDefName);
                    if (sd != null)
                    {
                        IntVec3 cell = launcher != null ? launcher.Position : origin.ToIntVec3();
                        st.sustainer = sd.TrySpawnSustainer(SoundInfo.InMap(new TargetInfo(cell, soundMap), MaintenanceType.PerTick));
                    }
                }
            }
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            // PerTick 维护型 sustainer：每个存活弹每 tick 续约，全灭后自动停
            if (soundMap != null && beamSounds.TryGetValue(soundMap.Index, out BeamSoundState st))
            {
                st.sustainer?.Maintain();
            }
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            base.Destroy(mode);
            if (soundMap != null && beamSounds.TryGetValue(soundMap.Index, out BeamSoundState st))
            {
                st.refs--;
                if (st.refs <= 0)
                {
                    st.sustainer?.End();
                    beamSounds.Remove(soundMap.Index);
                }
                soundMap = null;
            }
        }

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
            // 命中电光闪（连射多弹按概率稀释，避免满屏爆闪）
            if (map != null && !map.Disposed && Rand.Chance(Ext.impactFlashChance))
            {
                FleckMaker.ThrowLightningGlow(pos, map, 1.1f);
            }
        }
    }
}
