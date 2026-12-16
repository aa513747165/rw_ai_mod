using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>锚点类型：Boss 锚点指定 PawnKindDef；守卫锚点指定派系。</summary>
    public enum DungeonAnchorKind
    {
        Boss,
        Guard,
    }

    /// <summary>蓝图锚点参数：kind 决定 gizmo 菜单内容（Boss 池 / 敌对派系列表）。</summary>
    public class CompProperties_DungeonAnchor : CompProperties
    {
        public DungeonAnchorKind kind;

        public CompProperties_DungeonAnchor()
        {
            compClass = typeof(CompDungeonAnchor);
        }
    }

    /// <summary>盖章时解析出的锚点落点：世界格 + 配置（Boss=PawnKindDef defName，守卫=FactionDef defName）。</summary>
    public struct DungeonAnchorPoint
    {
        public IntVec3 Cell;
        public string Config;
    }

    /// <summary>
    /// 副本蓝图锚点（玩家在殖民地摆出的小标记建筑）：gizmo 菜单指定 Boss 种类或守卫派系，
    /// 配置随框选存入副本蓝图（DungeonBlueprintEntry.anchorConfig）；据点按蓝图盖章时锚点不落成建筑，
    /// 改为在锚点位生成指定生物（Boss 与随机 Boss 池并存，守卫为额外增援、原守卫照常）。
    /// </summary>
    public class CompDungeonAnchor : ThingComp
    {
        /// <summary>当前配置：Boss 锚点 = PawnKindDef defName；守卫锚点 = FactionDef defName（空 = 未指定）。</summary>
        public string config;

        private CompProperties_DungeonAnchor Props
        {
            get { return (CompProperties_DungeonAnchor)props; }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref config, "config");
        }

        /// <summary>当前配置的显示名（未解析/未指定返回 null）。</summary>
        public string ConfigLabel()
        {
            if (config.NullOrEmpty())
                return null;
            if (Props.kind == DungeonAnchorKind.Boss)
            {
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(config);
                return kind != null ? kind.LabelCap.ToString() : config;
            }
            FactionDef fd = DefDatabase<FactionDef>.GetNamedSilentFail(config);
            return fd != null ? fd.LabelCap.ToString() : config;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;
            Command_Action pick = new Command_Action();
            string current = ConfigLabel();
            if (Props.kind == DungeonAnchorKind.Boss)
            {
                pick.defaultLabel = "选择 Boss" + (current != null ? "（当前：" + current + "）" : "");
                pick.defaultDesc = "指定本锚点生成的 Boss 种类（候选 = Boss 池全库扫描：可敌对化的高战力单位，原版/Mod 通吃）。\n\n把本锚点框选进副本蓝图后，使用本蓝图的据点生成时会在锚点位置额外生成该 Boss（与随机 Boss 池并存）。未指定时不生效。";
                pick.action = OpenBossMenu;
            }
            else
            {
                pick.defaultLabel = "选择派系" + (current != null ? "（当前：" + current + "）" : "");
                pick.defaultDesc = "指定本锚点生成守卫的派系。\n\n把本锚点框选进副本蓝图后，使用本蓝图的据点生成时会在锚点位置生成该派系的一小队守卫（额外增援，据点原守卫照常生成）。未指定时回退为据点宿主派系。";
                pick.action = OpenFactionMenu;
            }
            pick.icon = parent.def.uiIcon;
            yield return pick;
        }

        /// <summary>Boss 候选菜单：复用 BossPool 全库扫描（可敌对化、combatPower ≥ 门槛），按战力降序。</summary>
        private void OpenBossMenu()
        {
            List<PawnKindDef> kinds = BossPool.Candidates(null, BossPool.AutoScanMinCombatPower);
            if (kinds.Count == 0)
            {
                Messages.Message("没有可选的 Boss（全库扫描无候选）", MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (PawnKindDef kind in kinds)
            {
                PawnKindDef k = kind;
                string source = k.modContentPack != null && !k.modContentPack.IsCoreMod
                    ? " · " + k.modContentPack.Name
                    : "";
                options.Add(new FloatMenuOption(
                    k.LabelCap + "（" + k.defName + "，战力 " + k.combatPower.ToString("F0") + source + "）",
                    delegate { config = k.defName; }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        /// <summary>派系候选菜单：拥有战斗 PawnGroupMaker 的非玩家派系（含 Mod 派系），尊重派系黑名单设置。</summary>
        private void OpenFactionMenu()
        {
            List<FactionDef> defs = new List<FactionDef>();
            foreach (FactionDef fd in DefDatabase<FactionDef>.AllDefsListForReading)
            {
                if (fd == null || fd.isPlayer)
                    continue;
                if (MMTSettings.DungeonFactionBlacklisted(fd.defName))
                    continue;
                if (fd.pawnGroupMakers == null
                    || !fd.pawnGroupMakers.Any(m => m.kindDef == PawnGroupKindDefOf.Combat))
                    continue;
                defs.Add(fd);
            }
            defs.SortBy(fd => fd.label);
            if (defs.Count == 0)
            {
                Messages.Message("没有可选的派系（无拥有战斗小队配置的非玩家派系）", MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (FactionDef fd in defs)
            {
                FactionDef f = fd;
                string source = f.modContentPack != null && !f.modContentPack.IsCoreMod
                    ? " · " + f.modContentPack.Name
                    : "";
                options.Add(new FloatMenuOption(f.LabelCap + "（" + f.defName + source + "）",
                    delegate { config = f.defName; }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
