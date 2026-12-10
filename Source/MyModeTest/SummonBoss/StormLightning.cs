using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 风暴雷电框架（召唤兽 Boss · Saryth，移植自 RimWorld: Summons） ==========
    // 三件共用同一套"折线闪电"绘制（MMTBoltUtil：种子化抖动折线 + 双层光带，
    // 正交俯视可用的水平 quad，复用光柱贴图代码染色）：
    // ① 雷杖 Zap（Verb_Lightning）：必中单发——直接 TakeDamage，无命中率/弹体；
    // ② 球状闪电 StormNova（BallLightning）：蓄能 2s 后自身周围 r12 全部敌人+敌对炮塔
    //    同时落雷（EMP 先行再 Burn，原作 StormTargets.Strike）；
    // ③ 雷暴 Thunderstorm：天气切雷雨 → 云聚 6.4s → 目标区 r11 逐一点名落雷（0.12s  stagger）
    //    → 9.8s 全体再放一次电（带 EMP）→ 12.5s 天气还原。
    // 浸湿连携（Wetness.Conduct 雷伤×1.5）随 Kaethros 批次统一接入，本批留参数位。
    // 视觉参数全走 XML；雷暴调度器支持读档（天气引用/相位计时进存档，目标重新收集）。

    /// <summary>折线闪电绘制工具：双层（外宽暗/内窄亮）种子化抖动折线。</summary>
    public static class MMTBoltUtil
    {
        public const string BoltFxDefName = "MMT_BoltFX";

        /// <summary>在 from→to 之间生成一条持续数 tick 的闪电视觉。</summary>
        public static Thing_MMTBoltFX SpawnBolt(Map map, Vector3 from, Vector3 to, Color color, float width = 0.5f,
            string texPath = "Things/Mote/MMT_SkillBeam", int lifetimeTicks = 9)
        {
            if (map == null)
            {
                return null;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(BoltFxDefName);
            if (def == null)
            {
                Log.Error("[MMT] 找不到 " + BoltFxDefName + " 定义，无法绘制闪电");
                return null;
            }
            Thing_MMTBoltFX bolt = (Thing_MMTBoltFX)GenSpawn.Spawn(def, to.ToIntVec3(), map);
            bolt.Setup(from, to, color, width, texPath, lifetimeTicks);
            return bolt;
        }

        /// <summary>画一条折线闪电（seed 固定则逐帧稳定）：外层宽暗带 + 内层窄亮带。</summary>
        public static void DrawBolt(Map map, Vector3 from, Vector3 to, Material outerMat, Material innerMat,
            float width, int seed, float alpha)
        {
            if (map == null || map != Find.CurrentMap || outerMat == null || alpha <= 0.01f)
            {
                return;
            }
            from.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            to.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            float length = (to - from).MagnitudeHorizontal();
            if (length < 0.1f)
            {
                return;
            }
            // 分段抖动：每 1.2 格一个折点，垂直方向随机偏摆（种子固定保证逐帧同形）
            int segments = Mathf.Clamp(Mathf.RoundToInt(length / 1.2f), 2, 24);
            Rand.PushState(seed);
            try
            {
                Vector3 prev = from;
                Vector3 axis = (to - from).normalized;
                Vector3 perp = new Vector3(-axis.z, 0f, axis.x);
                for (int i = 1; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    Vector3 point = Vector3.Lerp(from, to, t);
                    if (i < segments)
                    {
                        point += perp * Rand.Range(-0.45f, 0.45f);
                    }
                    DrawStrip(prev, point, outerMat, width * alpha);
                    if (innerMat != null)
                    {
                        DrawStrip(prev, point, innerMat, width * 0.45f * alpha);
                    }
                    prev = point;
                }
            }
            finally
            {
                Rand.PopState();
            }
        }

        private static void DrawStrip(Vector3 a, Vector3 b, Material mat, float width)
        {
            if (width <= 0.01f)
            {
                return;
            }
            Vector3 mid = (a + b) * 0.5f;
            float len = (b - a).MagnitudeHorizontal();
            if (len < 0.02f)
            {
                return;
            }
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(mid, Quaternion.AngleAxis(Vector3Utility.AngleFlat(b - a), Vector3.up),
                    new Vector3(width, 1f, len + width)), mat, 0);
        }
    }

    /// <summary>闪电视觉实体：一条固定形状的折线闪电，存活数 tick 淡出。</summary>
    public class Thing_MMTBoltFX : Thing
    {
        private Vector3 from;
        private Vector3 to;
        private Color color = Color.white;
        private float width = 0.5f;
        private int ticksLeft = -1;
        private int lifetime = 9;
        private int seed;
        private Material outerMat;
        private Material innerMat;

        public void Setup(Vector3 from, Vector3 to, Color color, float width, string texPath, int lifetimeTicks)
        {
            this.from = from;
            this.to = to;
            this.color = color;
            this.width = width;
            lifetime = Mathf.Max(1, lifetimeTicks);
            ticksLeft = lifetime;
            seed = Rand.Int;
            Color outer = color;
            outer.a = 0.75f;
            outerMat = MaterialPool.MatFrom(texPath, ShaderDatabase.MoteGlow, outer);
            Color inner = Color.Lerp(color, Color.white, 0.65f);
            innerMat = MaterialPool.MatFrom(texPath, ShaderDatabase.MoteGlow, inner);
        }

        protected override void Tick()
        {
            base.Tick();
            if (--ticksLeft <= 0)
            {
                Destroy();
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (outerMat == null || Map != Find.CurrentMap)
            {
                return;
            }
            float alpha = Mathf.Clamp01(ticksLeft / (float)lifetime * 1.5f);
            MMTBoltUtil.DrawBolt(Map, from, to, outerMat, innerMat, width, seed, alpha);
        }
    }

    /// <summary>风暴系目标收集/结算（原作 StormTargets 复刻：敌对 pawn + 敌对炮塔，EMP 先行再 Burn）。</summary>
    public static class MMTStormTargets
    {
        /// <summary>圈内敌对 pawn + 敌对炮塔（按 thingID 排序，点名顺序稳定）。</summary>
        public static List<Thing> Around(Thing caster, Vector3 center, float radius)
        {
            Map map = caster.Map;
            List<Thing> result = new List<Thing>();
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (p != caster && !p.Dead && p.HostileTo(caster)
                    && (p.DrawPos - center).MagnitudeHorizontal() <= radius)
                {
                    result.Add(p);
                }
            }
            foreach (Building b in map.listerBuildings.allBuildingsNonColonist)
            {
                if (b is Building_Turret && GenHostility.HostileTo(b, caster)
                    && (b.TrueCenter() - center).MagnitudeHorizontal() <= radius)
                {
                    result.Add(b);
                }
            }
            result.SortBy(t => t.thingIDNumber);
            return result;
        }

        /// <summary>单次雷击结算：EMP（amount=emp 秒级压制值，原作同口径）先行，再 Burn 伤害。</summary>
        public static void Strike(Thing caster, Thing target, float damage, float penetration, int emp)
        {
            if (target == null || target.Destroyed || !target.Spawned)
            {
                return;
            }
            float angle = Vector3Utility.AngleFlat(target.DrawPos - caster.DrawPos);
            if (emp > 0)
            {
                target.TakeDamage(new DamageInfo(DamageDefOf.EMP, emp, 0f, angle, caster));
            }
            if (!target.Destroyed && target.Spawned)
            {
                target.TakeDamage(new DamageInfo(DamageDefOf.Burn, damage, penetration, angle, caster));
            }
        }
    }

    // ========== ① 雷杖（必中单发，原作 Verb_Lightning） ==========

    public class CompProperties_MMTLightningZap : CompProperties_AbilityEffect
    {
        public float damage = 34f;
        public float armorPenetration = 0.5f;
        public Color boltTint = new Color(0.62f, 0.78f, 1f);
        public float boltWidth = 0.55f;

        public CompProperties_MMTLightningZap()
        {
            compClass = typeof(CompAbilityEffect_MMTLightningZap);
        }
    }

    /// <summary>雷杖：必中（无命中率/弹体，直接结算）+ 杖尖到目标的折线闪电。</summary>
    public class CompAbilityEffect_MMTLightningZap : CompAbilityEffect
    {
        public new CompProperties_MMTLightningZap Props => (CompProperties_MMTLightningZap)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null || !target.IsValid)
            {
                return;
            }
            Vector3 hitPos = target.HasThing ? target.Thing.DrawPos : target.Cell.ToVector3Shifted();
            MMTBoltUtil.SpawnBolt(map, caster.DrawPos, hitPos, Props.boltTint, Props.boltWidth);
            FleckMaker.Static(hitPos, map, FleckDefOf.ExplosionFlash, 1.1f);
            if (target.Thing != null && !target.Thing.Destroyed)
            {
                float angle = Vector3Utility.AngleFlat(hitPos - caster.DrawPos);
                // 湿者雷伤 ×1.5（原作 Wetness.Conduct，Kaethros 批次接入）
                float damage = MMTWetnessUtil.Conduct(target.Thing, Props.damage);
                target.Thing.TakeDamage(new DamageInfo(DamageDefOf.Burn, damage, Props.armorPenetration,
                    angle, caster, null, caster.equipment?.Primary?.def));
            }
        }
    }

    // ========== ② 球状闪电（自身新星，原作 BallLightning） ==========

    public class CompProperties_MMTStormNova : CompProperties_AbilityEffect
    {
        /// <summary>蓄能秒（原作 Gather 2s）。</summary>
        public float gatherSeconds = 2f;
        public float radius = 12f;
        public float damage = 26f;
        public float armorPenetration = 0.5f;
        /// <summary>EMP 压制量（原作 Emp 8，0=不带 EMP）。</summary>
        public int emp = 8;
        public Color boltTint = new Color(0.62f, 0.78f, 1f);
        /// <summary>蓄能光环染色。</summary>
        public Color gatherTint = new Color(0.62f, 0.78f, 1f);

        public CompProperties_MMTStormNova()
        {
            compClass = typeof(CompAbilityEffect_MMTStormNova);
        }
    }

    public class CompAbilityEffect_MMTStormNova : CompAbilityEffect
    {
        public new CompProperties_MMTStormNova Props => (CompProperties_MMTStormNova)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_StormNova");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_StormNova 定义，无法施放球状闪电");
                return;
            }
            Thing_MMTStormNova nova = (Thing_MMTStormNova)GenSpawn.Spawn(def, caster.Position, map);
            nova.Setup(caster, Props);
        }
    }

    /// <summary>球状闪电实体：蓄能期自绘收拢光环，成型瞬间对圈内全部敌人同时落雷。</summary>
    public class Thing_MMTStormNova : Thing
    {
        private Thing caster;
        private CompProperties_MMTStormNova novaProps;
        private int gatherLeft = -1;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTStormNova p)
        {
            this.caster = caster;
            novaProps = p;
            gatherLeft = Mathf.Max(1, p.gatherSeconds.SecondsToTicks());
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || novaProps == null || Map == null || caster == null || caster.Destroyed || !caster.Spawned)
            {
                Destroy();
                return;
            }
            if (--gatherLeft > 0)
            {
                return;
            }
            Vector3 center = caster.DrawPos;
            foreach (Thing t in MMTStormTargets.Around(caster, center, novaProps.radius))
            {
                MMTBoltUtil.SpawnBolt(Map, center, MMTBoltSpot(t), novaProps.boltTint, 0.5f);
                FleckMaker.Static(MMTBoltSpot(t), Map, FleckDefOf.ExplosionFlash, 1.3f);
                MMTStormTargets.Strike(caster, t, novaProps.damage, novaProps.armorPenetration, novaProps.emp);
            }
            Destroy();
        }

        private static Vector3 MMTBoltSpot(Thing t)
        {
            return t is Pawn p ? p.DrawPos : t.TrueCenter();
        }

        /// <summary>蓄能自绘：施法者脚下光环由外向内收拢（脉冲圆环，半径=技能半径）。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (novaProps == null || caster == null || Map != Find.CurrentMap)
            {
                return;
            }
            float total = Mathf.Max(1, novaProps.gatherSeconds.SecondsToTicks());
            float t = 1f - gatherLeft / total;
            float ringRadius = Mathf.Lerp(novaProps.radius, 1f, MMTSweepBeamUtil.Smooth01(t));
            Color tint = novaProps.gatherTint;
            tint.a = 0.55f;
            MMTDelayedStrikeUtil.DrawWarningCircle(caster.Position, ringRadius, tint, gatherLeft);
        }
    }

    // ========== ③ 雷暴（区域点名 + 全体放电，原作 Thunderstorm） ==========

    public class CompProperties_MMTThunderstorm : CompProperties_MMTAoETargetBase
    {
        /// <summary>云聚秒（原作 Brink 6.4s，期间天气切雷雨、区域变暗）。</summary>
        public float cloudSeconds = 6.4f;
        /// <summary>首道落雷相对施放的秒（原作 Impact 7.6 + 0.1）。</summary>
        public float strikeStartSeconds = 7.7f;
        /// <summary>点名间隔 tick（原作 0.12s）。</summary>
        public int strikeIntervalTicks = 7;
        /// <summary>全体放电秒（原作 Discharge 9.8）。</summary>
        public float dischargeSeconds = 9.8f;
        /// <summary>天气还原秒（原作 DrawOff 12.5）。</summary>
        public float clearSeconds = 12.5f;
        /// <summary>落雷伤害/穿甲（原作 45 / 0.8）。</summary>
        public float damage = 45f;
        public float armorPenetration = 0.8f;
        /// <summary>放电 EMP 量（原作 12）。</summary>
        public int dischargeEmp = 12;
        /// <summary>落雷云高（格，北偏，原作 CloudHeight 9）。</summary>
        public float cloudHeight = 9f;
        public Color boltTint = new Color(0.62f, 0.78f, 1f);
        /// <summary>云聚期隆隆声音效名（null = 不播）。</summary>
        public string rumbleSoundDefName;

        public CompProperties_MMTThunderstorm()
        {
            compClass = typeof(CompAbilityEffect_MMTThunderstorm);
            radius = 11f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTThunderstorm : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTThunderstorm Props => (CompProperties_MMTThunderstorm)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_Thunderstorm");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_Thunderstorm 定义，无法召唤雷暴");
                return;
            }
            Thing_MMTThunderstorm storm = (Thing_MMTThunderstorm)GenSpawn.Spawn(def, target.Cell, map);
            storm.Setup(caster, Props, parent.def.defName);
        }
    }

    /// <summary>
    /// 雷暴调度器：天气切雷雨 → 云聚 → 圈内敌人逐一点名落雷（天空压落的闪电）→
    /// 全体放电（带 EMP）→ 天气还原。相位计时/原天气进存档；props 为 Def comp 属性对象不可存档，
    /// 改存 AbilityDef 名、读档后重新解析；目标名单懒收集，读档后重建。
    /// </summary>
    public class Thing_MMTThunderstorm : Thing
    {
        private Thing caster;
        private CompProperties_MMTThunderstorm stormProps;
        private string propsAbilityDefName;
        private int age;
        private WeatherDef before;
        private List<Thing> targets;
        private int struck;
        private int ticksUntilNext;
        private bool discharged;
        private bool cleared;

        public void Setup(Thing caster, CompProperties_MMTThunderstorm p, string abilityDefName)
        {
            this.caster = caster;
            stormProps = p;
            propsAbilityDefName = abilityDefName;
            before = Map.weatherManager.curWeather;
            WeatherDef storm = DefDatabase<WeatherDef>.GetNamedSilentFail("RainyThunderstorm");
            if (storm != null && before != storm)
            {
                Map.weatherManager.TransitionTo(storm);
            }
            if (!p.rumbleSoundDefName.NullOrEmpty())
            {
                SoundDef rumble = DefDatabase<SoundDef>.GetNamedSilentFail(p.rumbleSoundDefName);
                if (rumble != null)
                {
                    SoundStarter.PlayOneShot(rumble, new TargetInfo(Position, Map));
                }
            }
        }

        /// <summary>读档后从 AbilityDef 重新解析 props（comp 属性对象随 Def 常驻，无需存档本体）。</summary>
        private void ResolveProps()
        {
            if (stormProps != null || propsAbilityDefName.NullOrEmpty())
            {
                return;
            }
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(propsAbilityDefName);
            stormProps = def?.comps?.OfType<CompProperties_MMTThunderstorm>().FirstOrDefault();
        }

        private int StrikeStartTick => Mathf.Max(1, stormProps.strikeStartSeconds.SecondsToTicks());
        private int DischargeTick => Mathf.Max(1, stormProps.dischargeSeconds.SecondsToTicks());
        private int ClearTick => Mathf.Max(1, stormProps.clearSeconds.SecondsToTicks());

        protected override void Tick()
        {
            base.Tick();
            ResolveProps();
            if (stormProps == null || Map == null || caster == null || caster.Destroyed)
            {
                RestoreWeather();
                Destroy();
                return;
            }
            age++;
            Vector3 center = Position.ToVector3Shifted();
            if (age >= StrikeStartTick && targets == null)
            {
                targets = MMTStormTargets.Around(caster, center, stormProps.radius);
                ticksUntilNext = 1;
            }
            if (targets != null && --ticksUntilNext <= 0)
            {
                ticksUntilNext = Mathf.Max(1, stormProps.strikeIntervalTicks);
                while (struck < targets.Count)
                {
                    Thing t = targets[struck++];
                    if (t != null && t.Spawned && !t.Destroyed)
                    {
                        SkyStrike(t, 0);
                        break;
                    }
                }
            }
            if (!discharged && age >= DischargeTick)
            {
                discharged = true;
                foreach (Thing t in MMTStormTargets.Around(caster, center, stormProps.radius))
                {
                    SkyStrike(t, stormProps.dischargeEmp);
                }
            }
            if (!cleared && age >= ClearTick)
            {
                cleared = true;
                RestoreWeather();
                Destroy();
            }
        }

        /// <summary>一道天雷：云高（北偏）→ 目标的折线闪电 + 结算。</summary>
        private void SkyStrike(Thing t, int emp)
        {
            Vector3 spot = t is Pawn p ? p.DrawPos : t.TrueCenter();
            Vector3 sky = spot + new Vector3(Rand.Range(-1.5f, 1.5f), 0f, stormProps.cloudHeight);
            MMTBoltUtil.SpawnBolt(Map, sky, spot, stormProps.boltTint, 0.7f);
            FleckMaker.Static(spot, Map, FleckDefOf.ExplosionFlash, 1.6f);
            MMTStormTargets.Strike(caster, t, stormProps.damage, stormProps.armorPenetration, emp);
        }

        private void RestoreWeather()
        {
            Map map = Map ?? Find.CurrentMap;
            WeatherDef storm = DefDatabase<WeatherDef>.GetNamedSilentFail("RainyThunderstorm");
            if (map != null && before != null && storm != null
                && map.weatherManager.curWeather == storm && before != storm)
            {
                map.weatherManager.TransitionTo(before);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Defs.Look(ref before, "before");
            Scribe_Values.Look(ref propsAbilityDefName, "propsAbilityDefName");
            Scribe_Values.Look(ref age, "age");
            Scribe_Values.Look(ref struck, "struck");
            Scribe_Values.Look(ref discharged, "discharged");
            Scribe_Values.Look(ref cleared, "cleared");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ResolveProps();
            }
        }
    }
}
