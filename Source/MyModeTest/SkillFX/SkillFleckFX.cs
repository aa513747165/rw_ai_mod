using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // ========== 施法点缀 fleck 桶 ==========
    // 施放技能时在施法者与/或目标位置各放一批装饰 fleck（纯视觉，无伤害逻辑），
    // fleck 走 XML defName 字符串静默解析（缺席不报错、不挡 def 加载），
    // 数量/缩放/散布半径全部 XML 透传，C# 只保留兜底默认值。

    public class CompProperties_MMTFleckFX : CompProperties_AbilityEffect
    {
        /// <summary>施法者位置播放的 fleck。</summary>
        public string casterFleckDefName;
        /// <summary>目标位置播放的 fleck。</summary>
        public string targetFleckDefName;
        /// <summary>两处各放多少个。</summary>
        public int casterCount = 1;
        public int targetCount = 1;
        /// <summary>fleck 缩放。</summary>
        public float scale = 1f;
        /// <summary>多个时围绕中心的散布半径（格）。</summary>
        public float scatterRadius = 0.5f;

        public CompProperties_MMTFleckFX()
        {
            compClass = typeof(CompAbilityEffect_MMTFleckFX);
        }
    }

    /// <summary>施法点缀：施放瞬间在施法者与目标位置放装饰 fleck。</summary>
    public class CompAbilityEffect_MMTFleckFX : CompAbilityEffect
    {
        public new CompProperties_MMTFleckFX Props => (CompProperties_MMTFleckFX)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster?.Map;
            if (map == null)
            {
                return;
            }
            SpawnBurst(map, caster.Position, Props.casterFleckDefName, Props.casterCount);
            IntVec3 targetCell = target.Cell;
            if (targetCell.IsValid && targetCell.InBounds(map))
            {
                SpawnBurst(map, targetCell, Props.targetFleckDefName, Props.targetCount);
            }
        }

        /// <summary>在指定格放 count 个 fleck，多个时按散布半径随机散开。</summary>
        private void SpawnBurst(Map map, IntVec3 center, string fleckDefName, int count)
        {
            if (fleckDefName.NullOrEmpty() || count <= 0)
            {
                return;
            }
            FleckDef def = DefDatabase<FleckDef>.GetNamedSilentFail(fleckDefName);
            if (def == null)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = center.ToVector3Shifted();
                if (count > 1 && Props.scatterRadius > 0f)
                {
                    pos += new Vector3(Rand.Range(-Props.scatterRadius, Props.scatterRadius), 0f, Rand.Range(-Props.scatterRadius, Props.scatterRadius));
                }
                FleckMaker.Static(pos, map, def, Props.scale);
            }
        }
    }
}
