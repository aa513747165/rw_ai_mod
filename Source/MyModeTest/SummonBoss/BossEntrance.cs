using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>Boss 登场演出参数（召唤兽 Boss 系列共用）。视觉/音效全走 XML，C# 只留兜底。</summary>
    public class CompProperties_MMTBossEntrance : CompProperties
    {
        /// <summary>登场音效（Summon mod 原版 Entrance.ogg，缺省静默）。</summary>
        public string soundDefName;
        /// <summary>屏幕震动强度（0 = 不震）。</summary>
        public float shake = 1f;
        /// <summary>脚下尘爆个数。</summary>
        public int dustCount = 10;
        /// <summary>尘爆尺寸。</summary>
        public float dustSize = 2f;

        public CompProperties_MMTBossEntrance()
        {
            compClass = typeof(CompMMTBossEntrance);
        }
    }

    /// <summary>
    /// Boss 登场演出 comp：pawn 生成瞬间（非读档）播放专属登场音 + 屏幕震动 + 脚下尘爆。
    /// 原 Summons mod 的全套登场动画为定制代码，这里按移植计划简化为"生成演出+音效"。
    /// </summary>
    public class CompMMTBossEntrance : ThingComp
    {
        private CompProperties_MMTBossEntrance Props => (CompProperties_MMTBossEntrance)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (respawningAfterLoad || parent.Map == null)
            {
                return;
            }
            Map map = parent.Map;
            if (!Props.soundDefName.NullOrEmpty())
            {
                SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail(Props.soundDefName);
                if (sound != null)
                {
                    SoundStarter.PlayOneShot(sound, new TargetInfo(parent.Position, map));
                }
            }
            if (Props.shake > 0f && map == Find.CurrentMap)
            {
                Find.CameraDriver.shaker.DoShake(Props.shake);
            }
            for (int i = 0; i < Props.dustCount; i++)
            {
                Vector3 pos = parent.DrawPos + Gen.RandomHorizontalVector(1.2f);
                pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                FleckMaker.ThrowDustPuffThick(pos, map, Rand.Range(Props.dustSize * 0.7f, Props.dustSize * 1.3f),
                    new Color(0.75f, 0.7f, 0.62f));
            }
        }
    }
}
