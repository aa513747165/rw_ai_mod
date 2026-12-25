using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 圣物交互：放在殖民者背包中即可在选中该殖民者时直接显示底部主动按钮（含次数/回充与材料充能），
    /// 无需拖到地面点选，也不走 UseItem Job 寻路，跨图传送立即生效。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class ArchiteRelicGizmoPatch
    {
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || __instance.Dead || __instance.Faction == null || !__instance.Faction.IsPlayer)
                return;
            if (__instance.inventory?.innerContainer == null)
                return;

            List<Gizmo> extra = null;
            ThingOwner inv = __instance.inventory.innerContainer;
            for (int i = 0; i < inv.Count; i++)
            {
                Thing t = inv[i];
                if (t == null || t.Destroyed || t.def == null)
                    continue;
                MMTCollectibleExtension ext = t.def.GetModExtension<MMTCollectibleExtension>();
                if (ext == null || ext.relicTier <= 0)
                    continue;
                if (ext.actions == null || ext.actions.Count == 0)
                    continue;
                CompArchiteCharges charges = (t as ThingWithComps)?.GetComp<CompArchiteCharges>();
                if (charges == null)
                    continue;
                if (ext.maxCharges > 0 && charges.charges < 0)
                    charges.charges = ext.maxCharges;

                extra ??= new List<Gizmo>();
                foreach (ArchiteActionEntry action in ext.actions)
                {
                    if (action == null || action.effect == null)
                        continue;
                    int cost = UnityEngine.Mathf.Max(1, action.cost);
                    IArchiteChargePool pool = new RelicChargePool(charges, __instance);
                    bool afford = pool.CanAfford(cost);
                    string label = (action.label ?? t.Label) + pool.StatusSuffix;
                    string desc = "【圣物：" + t.LabelCap + "】\n" + (action.desc ?? "")
                        + "\n\n消耗次数：" + cost + "\n共享充能状态" + pool.StatusSuffix
                        + (ext.maxCharges > 0 && ext.rechargeTicks == 0 ? "\n本圣物不自动回充次数。" : "");
                    Command_Action cmd = new Command_Action
                    {
                        defaultLabel = label,
                        defaultDesc = desc,
                        icon = RelicIcon(action.iconPath, t),
                        action = delegate
                        {
                            ArchiteEffectRunner.RunAction(__instance, action, pool);
                            pool.FlushPendingDestroy();
                        }
                    };
                    if (!afford)
                        cmd.Disable("圣物次数不足，请等待自动回充或使用材料充能。");
                    extra.Add(cmd);
                }
                if (ext.rechargeThing != null && ext.maxCharges > 0)
                {
                    IArchiteChargePool pool = new RelicChargePool(charges, __instance);
                    bool can = pool.CanRechargeMaterial;
                    Command_Action recharge = new Command_Action
                    {
                        defaultLabel = pool.MaterialRechargeLabel,
                        defaultDesc = $"为圣物「{t.Label}」充能。\n当前状态：{pool.MaterialRechargeDisabledReason}",
                        icon = RelicIcon(actionIconSafe(ext), t),
                        action = delegate
                        {
                            if (pool.TryRechargeMaterial())
                                Messages.Message($"圣物「{t.Label}」充能完成。", __instance, MessageTypeDefOf.PositiveEvent);
                        }
                    };
                    if (!can)
                        recharge.Disable(pool.MaterialRechargeDisabledReason);
                    extra.Add(recharge);
                }
            }

            if (extra != null && extra.Count > 0)
            {
                List<Gizmo> combined = new List<Gizmo>(__result ?? new List<Gizmo>());
                combined.AddRange(extra);
                __result = combined;
            }
        }

        private static string actionIconSafe(MMTCollectibleExtension ext)
        {
            return ext.actions != null && ext.actions.Count > 0 ? ext.actions[0].iconPath : null;
        }

        private static UnityEngine.Texture2D RelicIcon(string path, Thing t)
        {
            if (!string.IsNullOrEmpty(path))
            {
                UnityEngine.Texture2D tex = ContentFinder<UnityEngine.Texture2D>.Get(path, false);
                if (tex != null)
                    return tex;
            }
            return t.def.uiIcon != null ? t.def.uiIcon : BaseContent.BadTex;
        }
    }
}
