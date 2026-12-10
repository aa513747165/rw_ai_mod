using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>
    /// 燃烧巨石投射物二段参数（Varkhan 灰烬之王 Special，对照原 Summons mod EmberRock）：
    /// 主爆炸走 projectile XML（Bomb 35 / 半径 2.9 / 穿甲 0.5），本扩展负责二段火焰爆炸、
    /// 落点残留石块、屏幕震动与飞行火焰拖尾。数值全走 XML。
    /// </summary>
    public class DefModExtension_MMTEmberRock : DefModExtension
    {
        /// <summary>二段火焰爆炸伤害类型（空 = Flame）。</summary>
        public string secondDamageDefName = "Flame";
        public int secondDamage = 8;
        public float secondRadius = 2.175f;
        public float secondArmorPenetration;
        public float secondChanceToStartFire = 0.7f;
        /// <summary>落点残留石块 ThingDef（空 = 不残留；原作为 ChunkSlate 兜底 ChunkGranite）。</summary>
        public string chunkDefName = "ChunkGranite";
        /// <summary>落地屏幕震动强度（0 = 不震）。</summary>
        public float shake = 3f;
        /// <summary>飞行火焰拖尾 FleckDef（空 = 不喷）。</summary>
        public string trailFleckDefName = "MMT_Fleck_BuffSpark";
        /// <summary>拖尾间隔 tick。</summary>
        public int trailEveryTicks = 2;
    }

    /// <summary>
    /// 燃烧巨石：迫击炮式高抛燃烧岩石（arcHeightFactor 抛物线 + 阴影，飞行喷火焰拖尾），
    /// 落地主爆炸（XML Bomb）+ 二段火焰爆炸 + 落点残留石块 + 屏幕震动。
    /// 主爆炸已在 base.Impact 内结算并销毁本体，二段用先捕获的 Map/Position 补算。
    /// </summary>
    public class Projectile_MMTEmberRock : Projectile_Explosive
    {
        private DefModExtension_MMTEmberRock ext;
        private int trailAccum;

        private DefModExtension_MMTEmberRock Ext =>
            ext ?? (ext = def.GetModExtension<DefModExtension_MMTEmberRock>() ?? new DefModExtension_MMTEmberRock());

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (landed || Map == null)
            {
                return;
            }
            // 飞行拖尾：点燃的巨石沿途洒火星
            trailAccum += delta;
            if (trailAccum >= Mathf.Max(1, Ext.trailEveryTicks))
            {
                trailAccum = 0;
                FleckDef fleck = Ext.trailFleckDefName.NullOrEmpty()
                    ? null
                    : DefDatabase<FleckDef>.GetNamedSilentFail(Ext.trailFleckDefName);
                if (fleck != null)
                {
                    Vector3 pos = DrawPos;
                    pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                    FleckCreationData data = FleckMaker.GetDataStatic(pos, Map, fleck, Rand.Range(0.5f, 0.9f));
                    data.velocity = new Vector3(Rand.Range(-0.4f, 0.4f), 0f, Rand.Range(-0.4f, 0.4f));
                    data.instanceColor = new Color(1f, Rand.Range(0.4f, 0.65f), 0.15f);
                    Map.flecks.CreateFleck(data);
                }
            }
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 pos = Position;
            base.Impact(hitThing, blockedByShield);
            if (map == null || blockedByShield)
            {
                return;
            }
            DefModExtension_MMTEmberRock p = Ext;
            // 二段火焰爆炸（无二次视觉/音效，纯伤害层，引燃地面走原版火蔓延）
            if (p.secondDamage > 0)
            {
                DamageDef flame = p.secondDamageDefName.NullOrEmpty()
                    ? DamageDefOf.Flame
                    : DefDatabase<DamageDef>.GetNamedSilentFail(p.secondDamageDefName) ?? DamageDefOf.Flame;
                GenExplosion.DoExplosion(pos, map, p.secondRadius, flame, launcher,
                    damAmount: p.secondDamage, armorPenetration: p.secondArmorPenetration,
                    chanceToStartFire: p.secondChanceToStartFire,
                    doVisualEffects: false, doSoundEffects: false);
            }
            // 落点残留石块（原作为可拾取的整石）
            if (!p.chunkDefName.NullOrEmpty() && pos.IsValid && pos.InBounds(map) && pos.Standable(map)
                && pos.GetFirstItem(map) == null)
            {
                ThingDef chunk = DefDatabase<ThingDef>.GetNamedSilentFail(p.chunkDefName);
                if (chunk != null)
                {
                    GenSpawn.Spawn(chunk, pos, map);
                }
            }
            if (p.shake > 0f && map == Find.CurrentMap)
            {
                Find.CameraDriver.shaker.DoShake(p.shake);
            }
        }
    }
}
