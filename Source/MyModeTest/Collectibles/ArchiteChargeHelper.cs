using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>充能池计算与材料充能共用静态逻辑。</summary>
    public static class ArchiteChargeLogic
    {
        public static void EnsureInit(ref int charges, int initialCharges, int maxCharges)
        {
            if (charges < 0)
                charges = maxCharges <= 0 ? 0 : (initialCharges >= 0 ? Mathf.Min(initialCharges, maxCharges) : maxCharges);
        }

        public static void TickRecharge(ref int charges, ref int ticksUntilRecharge, int delta, int maxCharges, int rechargeTicks)
        {
            if (maxCharges <= 0 || rechargeTicks <= 0 || charges >= maxCharges)
            {
                if (charges >= maxCharges && maxCharges > 0)
                    ticksUntilRecharge = 0;
                return;
            }
            ticksUntilRecharge += delta;
            while (ticksUntilRecharge >= rechargeTicks && charges < maxCharges)
            {
                ticksUntilRecharge -= rechargeTicks;
                charges++;
            }
            if (charges >= maxCharges)
                ticksUntilRecharge = 0;
        }

        private static void CollectMaterialStacks(Pawn user, ThingDef matDef, Thing exclude, List<Thing> outStacks)
        {
            outStacks.Clear();
            if (matDef == null)
                return;
            ThingOwner inv = user?.inventory?.innerContainer;
            if (inv != null)
            {
                for (int i = 0; i < inv.Count; i++)
                {
                    Thing t = inv[i];
                    if (t != null && t != exclude && t.def == matDef && !t.Destroyed)
                        outStacks.Add(t);
                }
            }
            if (user != null && user.Spawned && user.Map != null)
            {
                List<Thing> ground = user.Map.listerThings.ThingsOfDef(matDef);
                for (int i = 0; i < ground.Count; i++)
                {
                    Thing t = ground[i];
                    if (t != null && t != exclude && t.Spawned && t.Position.DistanceTo(user.Position) <= 5f)
                        outStacks.Add(t);
                }
            }
        }

        public static int AvailableMaterial(Pawn user, ThingDef matDef, Thing exclude = null)
        {
            List<Thing> stacks = new List<Thing>();
            CollectMaterialStacks(user, matDef, exclude, stacks);
            int sum = 0;
            for (int i = 0; i < stacks.Count; i++)
                sum += stacks[i].stackCount;
            return sum;
        }

        public static bool ConsumeMaterial(Pawn user, ThingDef matDef, int count, Thing exclude = null)
        {
            if (matDef == null || count <= 0)
                return false;
            List<Thing> stacks = new List<Thing>();
            CollectMaterialStacks(user, matDef, exclude, stacks);
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
                total += stacks[i].stackCount;
            if (total < count)
                return false;
            int need = count;
            for (int i = 0; i < stacks.Count && need > 0; i++)
            {
                Thing s = stacks[i];
                int take = Mathf.Min(need, s.stackCount);
                Thing piece = s.SplitOff(take);
                piece?.Destroy(DestroyMode.Vanish);
                need -= take;
            }
            return need == 0;
        }

        public static string RechargeTimeText(int ticksLeft)
        {
            if (ticksLeft <= 0)
                return string.Empty;
            return ticksLeft.ToStringTicksToPeriod();
        }

        public static string BuildPoolStatus(int charges, int maxCharges, int rechargeTicks, int ticksUntilRecharge)
        {
            string s = maxCharges > 0 ? $"（{charges}/{maxCharges} 次）" : "（∞）";
            if (maxCharges > 0 && charges < maxCharges && rechargeTicks > 0)
            {
                int left = Mathf.Max(0, rechargeTicks - ticksUntilRecharge);
                s = s.TrimEnd('）') + "，下一格回充 " + RechargeTimeText(left) + "）";
            }
            return s;
        }

        public static string BuildMaterialLabel(ThingDef mat, int itemCount, int amount)
        {
            return $"材料充能（{mat?.label ?? "能量结晶"}×{itemCount} → +{amount} 次）";
        }
    }

    /// <summary>圣物物品上的充能组件（也用于按组件状态延迟销毁）。</summary>
    public class CompProperties_ArchiteCharges : CompProperties
    {
        public int maxCharges = 1;
        public int rechargeTicks = 0;
        public int initialCharges = -1;
        public ThingDef rechargeThing;
        public int rechargeItemCount = 1;
        public int rechargeAmount = 1;
        public bool destroyOnEmpty = false;

        public CompProperties_ArchiteCharges()
        {
            compClass = typeof(CompArchiteCharges);
        }
    }

    public class CompArchiteCharges : ThingComp
    {
        public int charges = -1;
        public int ticksUntilRecharge;
        public bool pendingDestroy;

        public CompProperties_ArchiteCharges Props => (CompProperties_ArchiteCharges)props;

        public override void PostPostMake()
        {
            base.PostPostMake();
            ArchiteChargeLogic.EnsureInit(ref charges, Props.initialCharges, Props.maxCharges);
        }

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (pendingDestroy)
            {
                if (!parent.Destroyed)
                    parent.Destroy(DestroyMode.Vanish);
                return;
            }
            ArchiteChargeLogic.EnsureInit(ref charges, Props.initialCharges, Props.maxCharges);
            ArchiteChargeLogic.TickRecharge(ref charges, ref ticksUntilRecharge, delta, Props.maxCharges, Props.rechargeTicks);
        }

        public bool CanAfford(int cost) => charges >= Mathf.Max(1, cost);

        public bool TryConsume(int cost)
        {
            cost = Mathf.Max(1, cost);
            if (charges < cost)
                return false;
            charges -= cost;
            if (charges <= 0 && Props.destroyOnEmpty)
                pendingDestroy = true;
            return true;
        }

        public void FlushPendingDestroy()
        {
            if (pendingDestroy && !parent.Destroyed)
                parent.Destroy(DestroyMode.Vanish);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref charges, "charges", -1);
            Scribe_Values.Look(ref ticksUntilRecharge, "ticksUntilRecharge", 0);
            Scribe_Values.Look(ref pendingDestroy, "pendingDestroy", false);
        }
    }

    /// <summary>限时增益 HediffComp（Runner 直接 AddHediff 时使用，到期自动移除并序列化剩余时间）。</summary>
    public class HediffCompProperties_MMTDuration : HediffCompProperties
    {
        public int durationTicks = 3600;
        public bool showRemainingTime = true;

        public HediffCompProperties_MMTDuration()
        {
            compClass = typeof(HediffComp_MMTDuration);
        }
    }

    public class HediffComp_MMTDuration : HediffComp
    {
        public int ticksLeft = -1;

        private HediffCompProperties_MMTDuration Props => (HediffCompProperties_MMTDuration)props;

        public override void CompPostMake()
        {
            base.CompPostMake();
            if (ticksLeft < 0)
                ticksLeft = Props.durationTicks;
        }

        public void SetDuration(int duration)
        {
            ticksLeft = Mathf.Max(1, duration);
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            ticksLeft -= delta;
            if (ticksLeft <= 0 && Pawn?.health != null)
                Pawn.health.RemoveHediff(parent);
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref ticksLeft, "ticksLeft", -1);
        }
    }

    /// <summary>基因充能池适配器。</summary>
    public class GeneChargePool : IArchiteChargePool
    {
        private readonly ArchiteGene gene;
        private readonly Pawn pawn;
        private readonly ArchiteGeneExtension ext;

        public GeneChargePool(ArchiteGene gene, Pawn pawn, ArchiteGeneExtension ext)
        {
            this.gene = gene;
            this.pawn = pawn;
            this.ext = ext;
        }

        public int Charges => gene.charges;
        public int MaxCharges => ext.maxCharges;
        public bool CanAfford(int cost) => ext.maxCharges <= 0 || gene.charges >= Mathf.Max(1, cost);
        public bool TryConsume(int cost)
        {
            if (ext.maxCharges <= 0)
                return true;
            cost = Mathf.Max(1, cost);
            if (gene.charges < cost)
                return false;
            gene.charges -= cost;
            return true;
        }

        public string StatusSuffix => ext.maxCharges > 0
            ? ArchiteChargeLogic.BuildPoolStatus(gene.charges, ext.maxCharges, ext.rechargeTicks, gene.ticksUntilRecharge)
            : string.Empty;

        public bool HasMaterialRecharge => ext.rechargeThing != null && ext.maxCharges > 0;
        public bool CanRechargeMaterial => HasMaterialRecharge && gene.charges < ext.maxCharges
            && ArchiteChargeLogic.AvailableMaterial(pawn, ext.rechargeThing) >= Mathf.Max(1, ext.rechargeItemCount);
        public bool TryRechargeMaterial()
        {
            if (!CanRechargeMaterial)
                return false;
            if (!ArchiteChargeLogic.ConsumeMaterial(pawn, ext.rechargeThing, Mathf.Max(1, ext.rechargeItemCount)))
                return false;
            gene.charges = Mathf.Min(ext.maxCharges, gene.charges + Mathf.Max(1, ext.rechargeAmount));
            return true;
        }
        public string MaterialRechargeLabel => ext.rechargeThing != null
            ? ArchiteChargeLogic.BuildMaterialLabel(ext.rechargeThing, ext.rechargeItemCount, ext.rechargeAmount) : "";
        public string MaterialRechargeDisabledReason
        {
            get
            {
                if (!HasMaterialRecharge) return "本基因不支持材料充能";
                if (gene.charges >= ext.maxCharges) return "充能已满";
                return $"缺少 {ext.rechargeThing.label}×{ext.rechargeItemCount}（背包或周围 5 格地面）";
            }
        }
        public void FlushPendingDestroy() { }
    }

    /// <summary>植入物充能池适配器。</summary>
    public class ImplantChargePool : IArchiteChargePool
    {
        private readonly Hediff_ArchiteImplant hediff;
        private readonly Pawn pawn;
        private readonly ArchiteImplantExtension ext;

        public ImplantChargePool(Hediff_ArchiteImplant hediff, Pawn pawn, ArchiteImplantExtension ext)
        {
            this.hediff = hediff;
            this.pawn = pawn;
            this.ext = ext;
        }

        public int Charges => hediff.charges;
        public int MaxCharges => ext.maxCharges;
        public bool CanAfford(int cost) => ext.maxCharges <= 0 || hediff.charges >= Mathf.Max(1, cost);
        public bool TryConsume(int cost)
        {
            if (ext.maxCharges <= 0)
                return true;
            cost = Mathf.Max(1, cost);
            if (hediff.charges < cost)
                return false;
            hediff.charges -= cost;
            return true;
        }

        public string StatusSuffix => ext.maxCharges > 0
            ? ArchiteChargeLogic.BuildPoolStatus(hediff.charges, ext.maxCharges, ext.rechargeTicks, hediff.ticksUntilRecharge)
            : string.Empty;

        public bool HasMaterialRecharge => ext.rechargeThing != null && ext.maxCharges > 0;
        public bool CanRechargeMaterial => HasMaterialRecharge && hediff.charges < ext.maxCharges
            && ArchiteChargeLogic.AvailableMaterial(pawn, ext.rechargeThing) >= Mathf.Max(1, ext.rechargeItemCount);
        public bool TryRechargeMaterial()
        {
            if (!CanRechargeMaterial)
                return false;
            if (!ArchiteChargeLogic.ConsumeMaterial(pawn, ext.rechargeThing, Mathf.Max(1, ext.rechargeItemCount)))
                return false;
            hediff.charges = Mathf.Min(ext.maxCharges, hediff.charges + Mathf.Max(1, ext.rechargeAmount));
            return true;
        }
        public string MaterialRechargeLabel => ext.rechargeThing != null
            ? ArchiteChargeLogic.BuildMaterialLabel(ext.rechargeThing, ext.rechargeItemCount, ext.rechargeAmount) : "";
        public string MaterialRechargeDisabledReason
        {
            get
            {
                if (!HasMaterialRecharge) return "本植入物不支持材料充能";
                if (hediff.charges >= ext.maxCharges) return "充能已满";
                return $"缺少 {ext.rechargeThing.label}×{ext.rechargeItemCount}（背包或周围 5 格地面）";
            }
        }
        public void FlushPendingDestroy() { }
    }

    /// <summary>圣物物品充能池适配器（carrier 为携带者或点击使用者，用于材料充能取料）。</summary>
    public class RelicChargePool : IArchiteChargePool
    {
        private readonly CompArchiteCharges comp;
        private readonly Pawn carrier;

        public RelicChargePool(CompArchiteCharges comp, Pawn carrier)
        {
            this.comp = comp;
            this.carrier = carrier;
        }

        public int Charges => comp.charges;
        public int MaxCharges => comp.Props.maxCharges;
        public bool CanAfford(int cost) => comp.CanAfford(cost);
        public bool TryConsume(int cost) => comp.TryConsume(cost);

        public string StatusSuffix => ArchiteChargeLogic.BuildPoolStatus(comp.charges, comp.Props.maxCharges,
            comp.Props.rechargeTicks, comp.ticksUntilRecharge) + (comp.Props.destroyOnEmpty ? "（耗尽即毁）" : "");

        public bool HasMaterialRecharge => comp.Props.rechargeThing != null && comp.Props.maxCharges > 0;
        public bool CanRechargeMaterial => HasMaterialRecharge && comp.charges < comp.Props.maxCharges
            && ArchiteChargeLogic.AvailableMaterial(carrier, comp.Props.rechargeThing, comp.parent)
                >= Mathf.Max(1, comp.Props.rechargeItemCount);
        public bool TryRechargeMaterial()
        {
            if (!CanRechargeMaterial)
                return false;
            if (!ArchiteChargeLogic.ConsumeMaterial(carrier, comp.Props.rechargeThing,
                    Mathf.Max(1, comp.Props.rechargeItemCount), comp.parent))
                return false;
            comp.charges = Mathf.Min(comp.Props.maxCharges, comp.charges + Mathf.Max(1, comp.Props.rechargeAmount));
            return true;
        }
        public string MaterialRechargeLabel => comp.Props.rechargeThing != null
            ? ArchiteChargeLogic.BuildMaterialLabel(comp.Props.rechargeThing, comp.Props.rechargeItemCount, comp.Props.rechargeAmount) : "";
        public string MaterialRechargeDisabledReason
        {
            get
            {
                if (!HasMaterialRecharge) return "本圣物不支持材料充能";
                if (comp.charges >= comp.Props.maxCharges) return "充能已满";
                return $"缺少 {comp.Props.rechargeThing.label}×{comp.Props.rechargeItemCount}（背包或周围 5 格地面）";
            }
        }
        public void FlushPendingDestroy() => comp.FlushPendingDestroy();
    }

    public static class ArchiteGizmoFactory
    {
        private static readonly Texture2D DefaultIcon = ContentFinder<Texture2D>.Get("UI/Commands/Psycast", false);

        public static List<Gizmo> BuildActionGizmos(Pawn user, List<ArchiteActionEntry> actions, IArchiteChargePool pool)
        {
            List<Gizmo> result = new List<Gizmo>();
            if (user == null || pool == null)
                return result;
            if (actions == null)
                actions = new List<ArchiteActionEntry>();
            foreach (ArchiteActionEntry action in actions)
            {
                if (action == null || action.effect == null)
                    continue;
                int cost = Mathf.Max(1, action.cost);
                bool afford = pool.CanAfford(cost);
                string label = (action.label ?? "超凡能力") + pool.StatusSuffix;
                string desc = (action.desc ?? "") + "\n\n消耗次数：" + cost;
                if (!string.IsNullOrEmpty(pool.StatusSuffix))
                    desc += "\n共享充能状态" + pool.StatusSuffix;
                Texture2D icon = !string.IsNullOrEmpty(action.iconPath)
                    ? ContentFinder<Texture2D>.Get(action.iconPath, false) : null;
                icon ??= DefaultIcon;
                Command_Action cmd = new Command_Action
                {
                    defaultLabel = label,
                    defaultDesc = desc,
                    icon = icon,
                    action = delegate
                    {
                        ArchiteEffectRunner.RunAction(user, action, pool);
                        pool.FlushPendingDestroy();
                    }
                };
                if (!afford)
                    cmd.Disable("次数不足（需要 " + cost + " 次），请等待回充或使用材料充能。");
                result.Add(cmd);
            }
            if (pool.HasMaterialRecharge)
            {
                bool can = pool.CanRechargeMaterial;
                Command_Action recharge = new Command_Action
                {
                    defaultLabel = pool.MaterialRechargeLabel,
                    defaultDesc = "使用能量结晶等材料为超凡能力直接充能。\n当前状态：" + pool.MaterialRechargeDisabledReason,
                    icon = DefaultIcon,
                    action = delegate
                    {
                        if (pool.TryRechargeMaterial())
                            Messages.Message("超凡充能完成：" + user.LabelShort + " 恢复了一批使用次数。", user, MessageTypeDefOf.PositiveEvent);
                    }
                };
                if (!can)
                    recharge.Disable(pool.MaterialRechargeDisabledReason);
                result.Add(recharge);
            }
            return result;
        }
    }
}
