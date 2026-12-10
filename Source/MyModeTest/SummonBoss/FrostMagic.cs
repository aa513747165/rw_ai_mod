using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 冰霜封印框架（召唤兽 Boss · 冬之姐妹，移植自 RimWorld: Summons 的 Frost/FrostBind/GlacierFall/PolarNight/IceNova） ==========
    // 核心状态 = 冰封 hediff（MMT_SummonFrozen）：封入冰块 12s（原作 720 tick）+ 同等时长眩晕，
    // 冰块实体（Thing_MMTFrozenBlock）跟随目标绘制 IceBlock 贴图；重复冰封=刷新时长（原作 renew）。
    // 碎冰（Shatter）：移除冰封并结算一次钝击（默认 40/AP0.6，冰川坠落/极夜覆盖），
    // 碎冰溅射 + 音效 + 震屏；Vaelith 近战命中冰封目标也会碎冰（BlowExtension shatters，
    // 走 DefModExtension_MMTMeleeProc + Verb_MeleeAttack 补丁，后续 Kaethros 浸湿/Raizan 溅射
    // 复用同一挂点）。
    // 技能：FrostBind 冰封（单体 1.35s 后封印）、GlacierFall 冰川坠落（8 块冰块错峰砸落，
    // 小块 r1.7 / 中央大块 r4.5，26/AP0.4 + 眩晕 90tick + 碎冰）、PolarNight 极夜
    // （r10 封印 30/AP1.0 + 冰封 → 全体碎冰 60/AP1.0；双子同图时另一位瞬移助阵）、
    // IceNova 冰环新星（r9 寒颤 -40% 移速 10s）。
    // 浸湿连携已接入（Kaethros 批次）：湿者冰封 ×1.5（720→1080tick=18s）。

    /// <summary>冰封/碎冰统一入口（原作 Frost 类复刻）。</summary>
    public static class MMTFrostUtil
    {
        public const string FrozenHediffDefName = "MMT_SummonFrozen";
        public const string ChilledHediffDefName = "MMT_SummonChilled";
        public const string IceBlockDefName = "MMT_FrozenBlock";
        public const int FrozenTicks = 720;

        private static HediffDef frozenDef;
        private static SoundDef iceHit;
        private static SoundDef iceShatter;

        public static HediffDef FrozenDef =>
            frozenDef ?? (frozenDef = DefDatabase<HediffDef>.GetNamedSilentFail(FrozenHediffDefName));

        /// <summary>是否处于冰封。</summary>
        public static bool IsFrozen(Pawn pawn)
        {
            return pawn != null && FrozenDef != null
                && pawn.health.hediffSet.GetFirstHediffOfDef(FrozenDef) != null;
        }

        /// <summary>冰封目标：冰封 hediff（720 tick，重复=刷新）+ 同时长眩晕 + 冰块实体 + 音效。</summary>
        public static void Freeze(Pawn target, Pawn by, int ticks = FrozenTicks)
        {
            if (target == null || target.Dead || !target.Spawned || FrozenDef == null)
            {
                return;
            }
            // 湿者冰控 ×1.5（原作 Wetness.FreezeFactor：浸湿目标冰封 720→1080tick=18s）
            if (MMTWetnessUtil.IsSoaked(target))
            {
                ticks = Mathf.RoundToInt(ticks * MMTWetnessUtil.ConductFactor);
            }
            // 已冰封：刷新（原作 renew——先移除再加回，顺带重置眩晕）
            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(FrozenDef);
            if (existing != null)
            {
                target.health.RemoveHediff(existing);
            }
            Hediff hediff = HediffMaker.MakeHediff(FrozenDef, target);
            HediffComp_Disappears disappears = hediff.TryGetComp<HediffComp_Disappears>();
            if (disappears != null)
            {
                disappears.ticksToDisappear = ticks;
            }
            target.health.AddHediff(hediff);
            target.stances?.stunner?.StunFor(ticks, by, false, false);
            target.pather?.StopDead();
            // 冰块实体：跟随目标绘制，hediff 消失即自毁。
            // 刷新场景下旧冰块不会因 IsFrozen 出现空档而自毁，先清掉再生成，避免叠双层贴图。
            ThingDef blockDef = DefDatabase<ThingDef>.GetNamedSilentFail(IceBlockDefName);
            if (blockDef != null)
            {
                foreach (Thing_MMTFrozenBlock old in target.Map.listerThings.ThingsOfDef(blockDef)
                    .OfType<Thing_MMTFrozenBlock>().Where(b => b.Tracks(target)).ToList())
                {
                    old.Destroy();
                }
                Thing_MMTFrozenBlock block = (Thing_MMTFrozenBlock)GenSpawn.Spawn(blockDef, target.Position, target.Map);
                block.Setup(target);
            }
            iceHit = iceHit ?? DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonIceHit");
            if (iceHit != null)
            {
                SoundStarter.PlayOneShot(iceHit, new TargetInfo(target.Position, target.Map));
            }
        }

        /// <summary>碎冰：目标处于冰封才生效——破冰结算一次钝击 + 碎冰溅射/音效/震屏，返回是否碎到了。</summary>
        public static bool Shatter(Pawn target, Pawn by, float damage = 40f, float penetration = 0.6f)
        {
            if (!IsFrozen(target))
            {
                return false;
            }
            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(FrozenDef);
            target.health.RemoveHediff(existing);
            target.stances?.stunner?.StopStun();
            Map map = target.MapHeld;
            if (map != null)
            {
                // 碎冰溅射：冰屑向四周飞散
                for (int i = 0; i < 10; i++)
                {
                    Vector3 pos = target.DrawPos + Gen.RandomHorizontalVector(0.5f);
                    pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                    FleckMaker.ThrowMicroSparks(pos, map);
                }
                FleckMaker.Static(target.DrawPos, map, FleckDefOf.ExplosionFlash, 1.4f);
                iceShatter = iceShatter ?? DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonIceShatter");
                if (iceShatter != null)
                {
                    SoundStarter.PlayOneShot(iceShatter, new TargetInfo(target.Position, map));
                }
                if (map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(1.2f);
                }
            }
            if (!target.Dead)
            {
                target.TakeDamage(new DamageInfo(DamageDefOf.Blunt, damage, penetration, -1f, by));
            }
            return true;
        }
    }

    /// <summary>冰块实体：跟随被冰封的 pawn 绘制 IceBlock 贴图，冰封解除/目标失效即自毁。</summary>
    public class Thing_MMTFrozenBlock : Thing
    {
        private Pawn target;
        private Material blockMat;
        private float drawSize = 1.6f;

        public void Setup(Pawn target)
        {
            this.target = target;
            drawSize = 1.1f + target.BodySize * 0.5f;
            blockMat = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/IceBlock", ShaderDatabase.Transparent,
                new Color(1f, 1f, 1f, 0.9f));
        }

        /// <summary>该冰块是否附着在指定 pawn 身上（刷新冰封时清理旧冰块用）。</summary>
        public bool Tracks(Pawn p)
        {
            return target == p;
        }

        protected override void Tick()
        {
            base.Tick();
            if (target == null || target.Destroyed || !target.Spawned || target.Dead || !MMTFrostUtil.IsFrozen(target))
            {
                Destroy();
                return;
            }
            if (target.Position != Position)
            {
                Position = target.Position;
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (blockMat == null || target == null || Map != Find.CurrentMap)
            {
                return;
            }
            Vector3 pos = target.DrawPos;
            pos.y = AltitudeLayer.Pawn.AltitudeFor() + 0.05f;
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(drawSize, 1f, drawSize)), blockMat, 0);
        }
    }

    // ========== Special · 冰封（FrostBind：单体 12s 封印） ==========

    public class CompProperties_MMTFrostBind : CompProperties_AbilityEffect
    {
        /// <summary>冰封时长 tick（原作 720 = 12s）。</summary>
        public int frozenTicks = 720;
        /// <summary>霜束染色。</summary>
        public Color boltTint = new Color(0.75f, 0.9f, 1f);

        public CompProperties_MMTFrostBind()
        {
            compClass = typeof(CompAbilityEffect_MMTFrostBind);
        }
    }

    /// <summary>冰封：霜束命中后把目标封进冰块（施法读条即原作的 Gather+Travel 1.35s）。</summary>
    public class CompAbilityEffect_MMTFrostBind : CompAbilityEffect
    {
        public new CompProperties_MMTFrostBind Props => (CompProperties_MMTFrostBind)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            if (!(target.Thing is Pawn victim) || victim.Dead || !victim.Spawned)
            {
                return;
            }
            MMTBoltUtil.SpawnBolt(caster.MapHeld, caster.DrawPos + new Vector3(0f, 0f, 1.05f),
                victim.DrawPos, Props.boltTint, 0.4f);
            MMTFrostUtil.Freeze(victim, caster, Props.frozenTicks);
        }
    }

    // ========== Nature · 冰环新星（IceNova：r9 寒颤减速） ==========

    public class CompProperties_MMTChillNova : CompProperties_AbilityEffect
    {
        public float radius = 9f;
        /// <summary>寒颤时长 tick（原作 600 = 10s）。</summary>
        public int chillTicks = 600;
        public Color ringTint = new Color(0.62f, 0.84f, 1f);
        /// <summary>冰环扩散秒数（原作 IceNovaFx Wave 0.55s）。</summary>
        public float ringSeconds = 0.55f;

        public CompProperties_MMTChillNova()
        {
            compClass = typeof(CompAbilityEffect_MMTChillNova);
        }
    }

    /// <summary>冰环新星：自身周围 r9 敌对 pawn 挂上寒颤（-40% 移速），冰环扩散视觉。</summary>
    public class CompAbilityEffect_MMTChillNova : CompAbilityEffect
    {
        public new CompProperties_MMTChillNova Props => (CompProperties_MMTChillNova)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            HediffDef chilled = DefDatabase<HediffDef>.GetNamedSilentFail(MMTFrostUtil.ChilledHediffDefName);
            if (map == null || chilled == null)
            {
                return;
            }
            foreach (Pawn p in MMTAbilityUtil.PawnsInRadius(caster.Position, map, Props.radius, caster, false, false))
            {
                Hediff hediff = MMTAbilityUtil.ApplyOrRefreshHediff(p, chilled);
                HediffComp_Disappears disappears = hediff.TryGetComp<HediffComp_Disappears>();
                if (disappears != null)
                {
                    disappears.ticksToDisappear = Props.chillTicks;
                }
                FleckMaker.ThrowMicroSparks(p.DrawPos, map);
            }
            // 冰环：若干冰屑沿半径向外抛（Fleck velocity 按 tick 推进：
            // 格/秒 ÷ 60 = 格/tick，同 SkillNova/SkillEmberBurst 惯例；airTimeLeft 让冰屑到边即散）
            float ringSpeed = Props.radius / Mathf.Max(0.05f, Props.ringSeconds) / 60f;
            for (int i = 0; i < 24; i++)
            {
                float angle = i * 15f;
                Vector3 pos = caster.DrawPos;
                pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                FleckCreationData data = FleckMaker.GetDataStatic(pos, map,
                    DefDatabase<FleckDef>.GetNamedSilentFail("MMT_Fleck_BuffSpark") ?? FleckDefOf.MicroSparks, 0.8f);
                data.velocity = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward * ringSpeed;
                data.airTimeLeft = Props.ringSeconds;
                data.instanceColor = Props.ringTint;
                map.flecks.CreateFleck(data);
            }
            SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonIceHit");
            if (sound != null)
            {
                SoundStarter.PlayOneShot(sound, new TargetInfo(caster.Position, map));
            }
        }
    }

    // ========== Special · 冰川坠落（GlacierFall：8 块冰块错峰砸落） ==========

    public class CompProperties_MMTGlacierFall : CompProperties_MMTAoETargetBase
    {
        /// <summary>小块数量与落点散布半径（原作 7 块 / 1.5~4 格）。</summary>
        public int smallBlocks = 7;
        /// <summary>小块伤害半径（原作 BlockReach 1.7）。</summary>
        public float smallRadius = 1.7f;
        /// <summary>首块落地秒 / 块间隔秒 / 中央大块落地秒（原作 1.35 + 0.15i / 2.45）。</summary>
        public float firstLandSeconds = 1.35f;
        public float landIntervalSeconds = 0.15f;
        public float lastLandSeconds = 2.45f;
        /// <summary>伤害/穿甲（原作 26 / 0.4）与眩晕 tick（原作 90）。</summary>
        public float damage = 26f;
        public float armorPenetration = 0.4f;
        public int stunTicks = 90;
        /// <summary>冰块坠落高度（格，北偏）。</summary>
        public float fallHeight = 6f;
        /// <summary>落地冰块滞留秒。</summary>
        public float lingerSeconds = 1.5f;

        public CompProperties_MMTGlacierFall()
        {
            compClass = typeof(CompAbilityEffect_MMTGlacierFall);
            radius = 4.5f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTGlacierFall : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTGlacierFall Props => (CompProperties_MMTGlacierFall)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_GlacierFall");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_GlacierFall 定义，无法发动冰川坠落");
                return;
            }
            Thing_MMTGlacierFall fall = (Thing_MMTGlacierFall)GenSpawn.Spawn(def, target.Cell, map);
            fall.Setup(caster, Props);
        }
    }

    /// <summary>冰川坠落调度器：小块错峰砸落（r1.7 冲击）+ 中央大块收尾（r4.5 冲击）；
    /// 冲击=碎冰 + 钝击 + 短眩晕。自绘坠落/滞留冰块。</summary>
    public class Thing_MMTGlacierFall : Thing
    {
        private struct Block
        {
            public Vector3 offset;
            public int landTick;
            public float size;
            public float spin;
            public bool last;
            public bool landed;
            public int landedAt;
            public Material mat;
        }

        private Thing caster;
        private CompProperties_MMTGlacierFall fallProps;
        private int age = -1;
        private List<Block> blocks;
        private HashSet<Pawn> struck = new HashSet<Pawn>();
        private SoundDef iceCrash;
        private SoundDef shatterSound;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTGlacierFall p)
        {
            this.caster = caster;
            fallProps = p;
            age = 0;
            iceCrash = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonIceCrash");
            shatterSound = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonIceShatter");
            Material chunk = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/IceChunk", ShaderDatabase.Transparent, Color.white);
            Material icicle = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/Icicle", ShaderDatabase.Transparent, Color.white);
            Material big = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/IceBlock", ShaderDatabase.Transparent, Color.white);
            blocks = new List<Block>();
            // 复刻原作 Plan：7 块环绕散布 + 1 块中央大块
            for (int i = 0; i < p.smallBlocks; i++)
            {
                float angle = (i * 51.42857f + Rand.Range(-22f, 22f)) * Mathf.Deg2Rad;
                float dist = Rand.Range(1.5f, 4f);
                blocks.Add(new Block
                {
                    offset = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist),
                    landTick = Mathf.RoundToInt((p.firstLandSeconds + i * p.landIntervalSeconds + Rand.Range(0f, 0.06f)) * 60f),
                    size = Rand.Range(1.1f, 1.6f),
                    spin = Rand.Range(-40f, 40f),
                    mat = Rand.Bool ? chunk : icicle
                });
            }
            blocks.Add(new Block
            {
                offset = Vector3.zero,
                landTick = Mathf.RoundToInt(p.lastLandSeconds * 60f),
                size = 3f,
                spin = Rand.Range(-15f, 15f),
                last = true,
                mat = big
            });
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || fallProps == null || blocks == null || Map == null)
            {
                Destroy();
                return;
            }
            age++;
            bool allDone = true;
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (!b.landed)
                {
                    if (age >= b.landTick)
                    {
                        b.landed = true;
                        b.landedAt = age;
                        blocks[i] = b;
                        Impact(b);
                    }
                    else
                    {
                        allDone = false;
                    }
                }
            }
            if (allDone && age > blocks[blocks.Count - 1].landTick + fallProps.lingerSeconds.SecondsToTicks())
            {
                Destroy();
            }
        }

        /// <summary>一块落地：圈内敌对 pawn 碎冰 + 钝击 + 眩晕（每人只被砸一次，原作 struck 集合）。</summary>
        private void Impact(Block b)
        {
            Map map = Map;
            IntVec3 cell = (Position.ToVector3Shifted() + b.offset).ToIntVec3();
            if (!cell.InBounds(map))
            {
                cell = Position;
            }
            float radius = b.last ? fallProps.radius : fallProps.smallRadius;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(b.last ? Position : cell, map, radius, true))
            {
                if (!(t is Pawn p) || p.Dead || p == caster || !p.HostileTo(caster) || struck.Contains(p))
                {
                    continue;
                }
                struck.Add(p);
                MMTFrostUtil.Shatter(p, caster as Pawn);
                if (p.Dead || !p.Spawned)
                {
                    continue;
                }
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, fallProps.damage, fallProps.armorPenetration,
                    -1f, caster));
                if (!p.Dead)
                {
                    p.stances?.stunner?.StunFor(fallProps.stunTicks, caster, false, true);
                }
            }
            if (iceCrash != null)
            {
                SoundStarter.PlayOneShot(iceCrash, new TargetInfo(cell, map));
            }
            if (b.last && shatterSound != null)
            {
                SoundStarter.PlayOneShot(shatterSound, new TargetInfo(Position, map));
            }
            if (map == Find.CurrentMap)
            {
                Find.CameraDriver.shaker.DoShake(b.last ? 2.2f : 0.7f);
            }
        }

        /// <summary>自绘：未落地=从北偏高空压落（旋转），已落地=滞留片刻后消失。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (blocks == null || Map != Find.CurrentMap)
            {
                return;
            }
            Vector3 center = Position.ToVector3Shifted();
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (b.mat == null)
                {
                    continue;
                }
                Vector3 pos = center + b.offset;
                float zOff;
                if (!b.landed)
                {
                    float fallTicks = Mathf.Max(1, fallProps.fallHeight * 10f);
                    float t = Mathf.Clamp01((age - (b.landTick - fallTicks)) / fallTicks);
                    if (t <= 0f)
                    {
                        continue;
                    }
                    zOff = fallProps.fallHeight * (1f - t);
                }
                else
                {
                    if (age > b.landedAt + fallProps.lingerSeconds.SecondsToTicks())
                    {
                        continue;
                    }
                    zOff = 0f;
                }
                pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                pos.z += zOff;
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(pos, Quaternion.AngleAxis(b.spin * (b.landed ? 1f : age * 0.15f), Vector3.up),
                        new Vector3(b.size, 1f, b.size)), b.mat, 0);
            }
        }
    }

    // ========== Ecstasy · 极夜（PolarNight：r10 封印 + 全体碎冰，双子合体技） ==========

    public class CompProperties_MMTPolarNight : CompProperties_MMTAoETargetBase
    {
        /// <summary>封印开始秒（原作 Impact 7.6 + 0.15）。</summary>
        public float sealStartSeconds = 7.75f;
        /// <summary>封印点名间隔 tick（原作 0.07s ≈ 4）。</summary>
        public int sealIntervalTicks = 4;
        /// <summary>碎冰开始秒（原作 Shatter 9.8）与间隔 tick（原作 0.05s ≈ 3）。</summary>
        public float shatterStartSeconds = 9.8f;
        public int shatterIntervalTicks = 3;
        /// <summary>封印伤害/穿甲（原作 30 / 1.0）与碎冰伤害/穿甲（原作 60 / 1.0）。</summary>
        public float sealDamage = 30f;
        public float sealArmorPenetration = 1f;
        public float shatterDamage = 60f;
        public float shatterArmorPenetration = 1f;
        /// <summary>冰封时长 tick（原作 720，碎冰提前解除）。</summary>
        public int frozenTicks = 720;
        /// <summary>预警圈染色。</summary>
        public Color warningTint = new Color(0.62f, 0.84f, 1f);
        /// <summary>另一位姐妹的种族 defName 列表（同图存在任一非自身的姐妹则瞬移到施法者身旁助阵，原作 SisterOf）。</summary>
        public List<string> sisterRaceDefNames;

        public CompProperties_MMTPolarNight()
        {
            compClass = typeof(CompAbilityEffect_MMTPolarNight);
            radius = 10f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTPolarNight : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTPolarNight Props => (CompProperties_MMTPolarNight)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_PolarNight");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_PolarNight 定义，无法发动极夜");
                return;
            }
            // 双子合体：另一位姐妹同图则拉到施法者身旁（原作 0.9s 瞬移演出）
            if (Props.sisterRaceDefNames != null && Props.sisterRaceDefNames.Count > 0)
            {
                foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
                {
                    if (p == caster || p.Dead || p.Downed || !Props.sisterRaceDefNames.Contains(p.def.defName))
                    {
                        continue;
                    }
                    IntVec3 cell = CellFinder.StandableCellNear(caster.Position, map, 2.5f);
                    if (cell.IsValid)
                    {
                        p.Position = cell;
                        p.Notify_Teleported(false, true);
                        p.pather?.StopDead();
                        FleckMaker.ThrowMicroSparks(p.DrawPos, map);
                    }
                    break;
                }
            }
            Thing_MMTPolarNight night = (Thing_MMTPolarNight)GenSpawn.Spawn(def, target.Cell, map);
            night.Setup(caster, Props);
        }
    }

    /// <summary>极夜调度器：预警（雪旋）→ 圈内敌人逐一点名封印（钝击+冰封）→ 全体逐一碎冰。</summary>
    public class Thing_MMTPolarNight : Thing
    {
        private Thing caster;
        private CompProperties_MMTPolarNight nightProps;
        private int age = -1;
        private List<Pawn> targets;
        private int sealedCount;
        private int shatteredCount;
        private int ticksUntilNextSeal;
        private int ticksUntilNextShatter;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTPolarNight p)
        {
            this.caster = caster;
            nightProps = p;
            age = 0;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || nightProps == null || Map == null || caster == null || caster.Destroyed)
            {
                Destroy();
                return;
            }
            age++;
            int sealStart = nightProps.sealStartSeconds.SecondsToTicks();
            int shatterStart = nightProps.shatterStartSeconds.SecondsToTicks();
            if (age >= sealStart && targets == null)
            {
                Vector3 center = Position.ToVector3Shifted();
                targets = new List<Pawn>();
                foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
                {
                    if (p != caster && !p.Dead && p.HostileTo(caster)
                        && (p.DrawPos - center).MagnitudeHorizontal() <= nightProps.radius)
                    {
                        targets.Add(p);
                    }
                }
                targets.SortBy(t => t.thingIDNumber);
                ticksUntilNextSeal = 1;
                ticksUntilNextShatter = Mathf.Max(1, shatterStart - sealStart);
            }
            if (targets == null)
            {
                // 预警期：雪旋粒子
                if (Map == Find.CurrentMap && age % 3 == 0)
                {
                    Vector3 pos = Position.ToVector3Shifted() + Gen.RandomHorizontalVector(nightProps.radius * 0.8f);
                    pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                    FleckMaker.ThrowMicroSparks(pos, Map);
                }
                return;
            }
            if (sealedCount < targets.Count && --ticksUntilNextSeal <= 0)
            {
                ticksUntilNextSeal = Mathf.Max(1, nightProps.sealIntervalTicks);
                while (sealedCount < targets.Count)
                {
                    Pawn p = targets[sealedCount++];
                    if (p != null && p.Spawned && !p.Dead)
                    {
                        p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, nightProps.sealDamage,
                            nightProps.sealArmorPenetration, -1f, caster));
                        if (p.Spawned && !p.Dead)
                        {
                            MMTFrostUtil.Freeze(p, caster as Pawn, nightProps.frozenTicks);
                        }
                        break;
                    }
                }
            }
            if (sealedCount >= targets.Count && --ticksUntilNextShatter <= 0 && shatteredCount < targets.Count)
            {
                ticksUntilNextShatter = Mathf.Max(1, nightProps.shatterIntervalTicks);
                while (shatteredCount < targets.Count)
                {
                    Pawn p = targets[shatteredCount++];
                    if (p != null && p.Spawned && !p.Dead)
                    {
                        MMTFrostUtil.Shatter(p, caster as Pawn, nightProps.shatterDamage, nightProps.shatterArmorPenetration);
                        break;
                    }
                }
            }
            if (shatteredCount >= targets.Count && age > shatterStart + 60)
            {
                Destroy();
            }
        }

        /// <summary>预警自绘：冰蓝脉冲圈（半径=极夜范围）。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (nightProps == null || Map != Find.CurrentMap || targets != null)
            {
                return;
            }
            MMTDelayedStrikeUtil.DrawWarningCircle(Position, nightProps.radius, nightProps.warningTint, age);
        }
    }

    // ========== 近战触发挂点（Vaelith 碎冰；Kaethros 浸湿 / Raizan 溅射后续批次复用） ==========

    /// <summary>近战触发扩展：挂种族 def，近战命中后对目标追加效果。</summary>
    public class DefModExtension_MMTMeleeProc : DefModExtension
    {
        /// <summary>命中冰封目标时碎冰（原作 Vaelith BlowExtension shatters）。</summary>
        public bool shatterFrozen;
        /// <summary>碎冰伤害/穿甲（0 = 用默认 40 / 0.6）。</summary>
        public float shatterDamage;
        public float shatterPenetration;
        /// <summary>命中浸湿目标（原作 Kaethros BlowExtension soaks）。</summary>
        public bool soaks;
        /// <summary>巨剑溅射：命中点该半径内的其他敌人溅射（原作 Raizan MercenaryExtension cleave 1.8，0=关闭）。</summary>
        public float cleaveRadius;
        /// <summary>溅射伤害/穿甲（原作 16 Cut / AP0.4）。</summary>
        public float cleaveDamage;
        public float cleavePenetration = 0.4f;
    }

    /// <summary>近战命中后处理：冰封目标被 Vaelith 击碎（原作 Patch_Verb_MeleeAttack 的 shatters 分支）。
    /// 注意：1.7 基类 Verb_MeleeAttack.ApplyMeleeDamageToTarget 是抽象方法（无方法体，补丁会炸 PatchAll），
    /// 必须打具体实现子类 Verb_MeleeAttackDamage（同 WeaponEnhance.cs Patch_WeaponOnHitMelee）。</summary>
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget")]
    public static class Patch_VerbMeleeAttack_MMTProc
    {
        public static void Postfix(Verb_MeleeAttack __instance, LocalTargetInfo target)
        {
            Pawn caster = __instance.CasterPawn;
            if (caster == null || !(target.Thing is Pawn victim) || victim.Dead)
            {
                return;
            }
            DefModExtension_MMTMeleeProc proc = caster.def.GetModExtension<DefModExtension_MMTMeleeProc>();
            if (proc == null)
            {
                return;
            }
            if (proc.shatterFrozen && MMTFrostUtil.IsFrozen(victim))
            {
                float damage = proc.shatterDamage > 0f ? proc.shatterDamage : 40f;
                float penetration = proc.shatterPenetration > 0f ? proc.shatterPenetration : 0.6f;
                MMTFrostUtil.Shatter(victim, caster, damage, penetration);
            }
            if (proc.soaks)
            {
                MMTWetnessUtil.Soak(victim);
            }
            // 巨剑溅射（原作 Raizan cleave：命中点 r1.8 内的其他敌人吃溅射）
            if (proc.cleaveRadius > 0f && proc.cleaveDamage > 0f && caster.Map != null)
            {
                float angle = (victim.DrawPos - caster.DrawPos).AngleFlat();
                foreach (Pawn p in caster.Map.mapPawns.AllPawnsSpawned)
                {
                    if (p == victim || p.Dead || !p.HostileTo(caster)
                        || (p.DrawPos - victim.DrawPos).MagnitudeHorizontal() > proc.cleaveRadius)
                    {
                        continue;
                    }
                    p.TakeDamage(new DamageInfo(DamageDefOf.Cut, proc.cleaveDamage,
                        proc.cleavePenetration, angle, caster));
                }
            }
        }
    }
}
