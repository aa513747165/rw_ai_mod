using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>
    /// 敌意感应开关 Comp：周期性扫描原版攻击目标缓存（attackTargetsCache，WVC Wait-enemy 同款判敌方案），
    /// 图上存在活动的敌对目标时自动通电，清空后自动断电。提供 Gizmo 在 自动/强制通电/强制断电 三档间切换。
    /// </summary>
    public class CompEnemyDetector : ThingComp
    {
        /// <summary>工作模式：自动感应 / 强制通电 / 强制断电。</summary>
        public enum SwitchMode
        {
            Auto,
            ForceOn,
            ForceOff
        }

        /// <summary>扫描间隔（tick），与 WVC 的 enemyCheckDelay 默认一致（2 秒）。</summary>
        private const int CheckInterval = 120;

        private SwitchMode mode = SwitchMode.Auto;
        private CompFlickable flickable;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            flickable = parent.GetComp<CompFlickable>();
            RefreshPower();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref mode, "MMT_enemySwitchMode", SwitchMode.Auto);
        }

        /// <summary>轮询入口：哈希分帧，多台开关错开扫描节拍，不集中在同一 tick。</summary>
        public override void CompTick()
        {
            base.CompTick();
            if (parent.IsHashIntervalTick(CheckInterval))
            {
                RefreshPower();
            }
        }

        /// <summary>按当前模式计算并应用通断状态，仅状态变化时写入（避免反复触发电网重建）。</summary>
        public void RefreshPower()
        {
            if (flickable == null || parent.Map == null)
            {
                return;
            }
            bool on;
            switch (mode)
            {
                case SwitchMode.ForceOn:
                    on = true;
                    break;
                case SwitchMode.ForceOff:
                    on = false;
                    break;
                default:
                    on = AnyHostileOnMap(parent.Map);
                    break;
            }
            if (flickable.SwitchIsOn != on)
            {
                flickable.SwitchIsOn = on;
            }
        }

        /// <summary>
        /// 图上是否存在活动的敌对目标（WVC Wait-enemy 的判敌口径）：遍历原版攻击目标缓存中
        /// 对玩家派系敌对的登记目标（袭击/围攻/兽群等由原版注册维护，派系关系翻转、单位进出场
        /// 均由原版 Notify_FactionHostilityChanged / Notify_ThingSpawned / Notify_ThingDespawned 驱动，
        /// 扫描方无需自己跟踪事件），跳过被原版威胁屏蔽的目标（休眠机械集群与 Anomaly 休眠实体、
        /// 倒地不起、非攻击性游荡者、心灵隐身等，见 Pawn.ThreatDisabled）。
        /// 与 WVC 的差异：不做可达性过滤——感应开关常埋在墙后，"敌人能摸到开关"不是通电条件。
        /// </summary>
        private static bool AnyHostileOnMap(Map map)
        {
            Faction player = Faction.OfPlayer;
            if (map == null || player == null)
            {
                return false;
            }
            foreach (IAttackTarget target in map.attackTargetsCache.TargetsHostileToFaction(player))
            {
                if (!target.ThreatDisabled(null))
                {
                    return true;
                }
            }
            return false;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }
            // 节点切换：自动 -> 强制通电 -> 强制断电 -> 自动
            yield return new Command_Action
            {
                defaultLabel = "感应模式：" + ModeLabel(),
                defaultDesc = "自动：有敌对目标时通电、清空后断电（每 2 秒扫描一次）。\n强制通电：忽略感应保持通电。\n强制断电：忽略感应保持断电。",
                icon = parent.def.uiIcon,
                action = delegate
                {
                    mode = (SwitchMode)(((int)mode + 1) % 3);
                    RefreshPower();
                }
            };
        }

        private string ModeLabel()
        {
            switch (mode)
            {
                case SwitchMode.ForceOn: return "强制通电";
                case SwitchMode.ForceOff: return "强制断电";
                default: return "自动";
            }
        }
    }

    /// <summary>感应开关的 CompProperties，仅用于挂上 <see cref="CompEnemyDetector"/>。</summary>
    public class CompProperties_EnemyDetector : CompProperties
    {
        public CompProperties_EnemyDetector()
        {
            compClass = typeof(CompEnemyDetector);
        }
    }
}
