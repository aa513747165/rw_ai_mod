using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 小人物品锁存档：Game.FillComponents 会自动实例化所有非抽象 GameComponent 子类，无需 XML 注册。
    /// 锁绑定 Thing 实例引用（随装备/背包序列化交叉引用恢复），与原版防具的 outfit 锁定（lockedApparel）相互独立。
    /// </summary>
    public sealed class MMTItemLockGameComponent : GameComponent
    {
        private List<Thing> lockedThings = new List<Thing>();

        public MMTItemLockGameComponent(Game game)
        {
        }

        public static MMTItemLockGameComponent Current
        {
            get { return Verse.Current.Game?.GetComponent<MMTItemLockGameComponent>(); }
        }

        public bool Contains(Thing thing)
        {
            return thing != null && lockedThings != null && lockedThings.Contains(thing);
        }

        public void SetLocked(Thing thing, bool locked)
        {
            if (thing == null)
                return;
            lockedThings ??= new List<Thing>();
            if (locked)
            {
                if (!lockedThings.Contains(thing))
                    lockedThings.Add(thing);
            }
            else
            {
                lockedThings.RemoveAll(t => t == thing || t == null);
            }
        }

        public int CountValid()
        {
            return lockedThings?.Count ?? 0;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref lockedThings, "lockedThings", LookMode.Reference);
            lockedThings ??= new List<Thing>();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                CleanupInvalid();
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            if (Find.TickManager != null && Find.TickManager.TicksGame % 600 == 0)
                CleanupInvalid();
        }

        private void CleanupInvalid()
        {
            lockedThings.RemoveAll(t => t == null || t.Destroyed);
        }
    }

    /// <summary>小人物品锁共用判定：只拦“离开该小人物品栏/身上”的路径，不拦吃掉、用药、强化、充能等内部消耗。</summary>
    public static class MMTItemLock
    {
        public const string LockedSuffix = "（物品锁）";

        private static Texture2D lockedIcon;
        private static Texture2D unlockedIcon;

        public static bool Enabled
        {
            get { return MMTSettings.ItemLockEnabled; }
        }

        public static Texture2D LockedIcon
        {
            get
            {
                EnsureIcons();
                return lockedIcon;
            }
        }

        public static Texture2D UnlockedIcon
        {
            get
            {
                EnsureIcons();
                return unlockedIcon;
            }
        }

        public static bool IsLocked(Thing thing)
        {
            if (!Enabled || thing == null || thing.Destroyed)
                return false;
            MMTItemLockGameComponent comp = MMTItemLockGameComponent.Current;
            return comp != null && comp.Contains(thing);
        }

        /// <summary>即使总开关暂时关闭也允许在 Gear 面板切换锁状态（与界面显示状态一致）。</summary>
        public static bool IsLockedStored(Thing thing)
        {
            if (thing == null || thing.Destroyed)
                return false;
            MMTItemLockGameComponent comp = MMTItemLockGameComponent.Current;
            return comp != null && comp.Contains(thing);
        }

        public static void Toggle(Thing thing)
        {
            if (thing == null)
                return;
            MMTItemLockGameComponent comp = MMTItemLockGameComponent.Current;
            if (comp == null)
                return;
            comp.SetLocked(thing, !comp.Contains(thing));
        }

        public static void SetLocked(Thing thing, bool locked)
        {
            MMTItemLockGameComponent.Current?.SetLocked(thing, locked);
        }

        public static bool IsGearContainerOwner(IThingHolder holder, out Pawn pawn)
        {
            if (holder is Pawn_InventoryTracker inv)
            {
                pawn = inv.pawn;
                return true;
            }
            if (holder is Pawn_ApparelTracker apparel)
            {
                pawn = apparel.pawn;
                return true;
            }
            if (holder is Pawn_EquipmentTracker eq)
            {
                pawn = eq.pawn;
                return true;
            }
            pawn = null;
            return false;
        }

        public static bool IsSamePawnGearHolder(IThingHolder holder, Pawn pawn)
        {
            return pawn != null && (ReferenceEquals(holder, pawn.inventory)
                || ReferenceEquals(holder, pawn.apparel)
                || ReferenceEquals(holder, pawn.equipment));
        }

        /// <summary>跨容器转移是否被锁拦截：只允许同一小人自己的装备/防具/背包三个容器之间互转。</summary>
        public static bool BlocksTransfer(ThingOwner source, Thing item, ThingOwner destination)
        {
            if (!IsLocked(item) || source == null)
                return false;
            if (!IsGearContainerOwner(source.Owner, out Pawn ownerPawn))
                return false;
            return destination == null || !IsSamePawnGearHolder(destination.Owner, ownerPawn);
        }

        public static void FillPawnGear(Pawn pawn, List<Thing> result)
        {
            result.Clear();
            if (pawn == null)
                return;
            if (pawn.equipment != null)
            {
                List<ThingWithComps> eq = pawn.equipment.AllEquipmentListForReading;
                for (int i = 0; i < eq.Count; i++)
                    if (eq[i] != null && !eq[i].Destroyed)
                        result.Add(eq[i]);
            }
            if (pawn.apparel != null)
            {
                List<Apparel> ap = pawn.apparel.WornApparel;
                for (int i = 0; i < ap.Count; i++)
                    if (ap[i] != null && !ap[i].Destroyed && !result.Contains(ap[i]))
                        result.Add(ap[i]);
            }
            if (pawn.inventory?.innerContainer != null)
            {
                ThingOwner inv = pawn.inventory.innerContainer;
                for (int i = 0; i < inv.Count; i++)
                    if (inv[i] != null && !inv[i].Destroyed && !result.Contains(inv[i]))
                        result.Add(inv[i]);
            }
        }

        public static int CountLockedOnPawn(Pawn pawn)
        {
            if (pawn == null)
                return 0;
            List<Thing> list = new List<Thing>();
            FillPawnGear(pawn, list);
            int count = 0;
            for (int i = 0; i < list.Count; i++)
                if (IsLockedStored(list[i]))
                    count++;
            return count;
        }

        public static void LockAllOnPawn(Pawn pawn)
        {
            MMTItemLockGameComponent comp = MMTItemLockGameComponent.Current;
            if (comp == null || pawn == null)
                return;
            List<Thing> list = new List<Thing>();
            FillPawnGear(pawn, list);
            for (int i = 0; i < list.Count; i++)
                comp.SetLocked(list[i], true);
        }

        public static void UnlockAllOnPawn(Pawn pawn)
        {
            MMTItemLockGameComponent comp = MMTItemLockGameComponent.Current;
            if (comp == null || pawn == null)
                return;
            List<Thing> list = new List<Thing>();
            FillPawnGear(pawn, list);
            for (int i = 0; i < list.Count; i++)
                comp.SetLocked(list[i], false);
        }

        public static bool WouldReplaceLockedApparel(Pawn_ApparelTracker tracker, Apparel newApparel)
        {
            if (!Enabled || tracker == null || newApparel?.def?.apparel == null || tracker.pawn?.RaceProps == null)
                return false;
            List<Apparel> worn = tracker.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel old = worn[i];
                if (old == null || ReferenceEquals(old, newApparel) || !IsLocked(old))
                    continue;
                if (!ApparelUtility.CanWearTogether(newApparel.def, old.def, tracker.pawn.RaceProps.body))
                    return true;
            }
            return false;
        }

        /// <summary>原版 AnythingToStrip 的后置过滤：仅当所有可剥物品都被 MMT 锁保护时返回 false，部分上锁仍可剥未锁物品。</summary>
        public static bool HasAnyUnlockedStripTarget(Pawn pawn)
        {
            if (pawn == null)
                return false;
            if (pawn.equipment != null)
            {
                List<ThingWithComps> eq = pawn.equipment.AllEquipmentListForReading;
                for (int i = 0; i < eq.Count; i++)
                    if (!IsLocked(eq[i]))
                        return true;
            }
            if (pawn.inventory?.innerContainer != null)
            {
                ThingOwner inv = pawn.inventory.innerContainer;
                for (int i = 0; i < inv.Count; i++)
                    if (!IsLocked(inv[i]))
                        return true;
            }
            if (pawn.apparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                {
                    Apparel ap = worn[i];
                    if (IsLocked(ap))
                        continue;
                    if (pawn.Destroyed || !pawn.apparel.IsLocked(ap))
                        return true;
                }
            }
            return false;
        }

        private static void EnsureIcons()
        {
            if (lockedIcon != null && unlockedIcon != null)
                return;
            lockedIcon = BuildLockTexture();
            unlockedIcon = BuildLockTexture();
        }

        private static Texture2D BuildLockTexture()
        {
            const int size = 24;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "MMT_ItemLockIcon",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color white = Color.white;
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = clear;
            for (int y = 2; y <= 13; y++)
            {
                for (int x = 5; x <= 18; x++)
                    pixels[y * size + x] = white;
            }
            for (int y = 13; y <= 20; y++)
            {
                for (int x = 7; x <= 16; x++)
                {
                    bool shackle = y >= 17 || x <= 8 || x >= 15;
                    if (shackle)
                        pixels[y * size + x] = white;
                }
            }
            // 锁孔镂空（深色透明），增强可辨识度
            pixels[10 * size + 11] = clear;
            pixels[11 * size + 11] = clear;
            pixels[12 * size + 11] = clear;
            pixels[10 * size + 12] = clear;
            pixels[11 * size + 12] = clear;
            pixels[12 * size + 12] = clear;
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
