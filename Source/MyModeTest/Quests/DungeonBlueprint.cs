using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>蓝图单格条目：建筑 defName/材质/相对偏移（选区左下角为原点）/朝向。</summary>
    public class DungeonBlueprintEntry : IExposable
    {
        public string defName;
        public string stuffDefName;
        public IntVec3 offset;
        public int rot;

        /// <summary>锚点配置（仅锚点建筑条目）：Boss 锚点 = PawnKindDef defName，守卫锚点 = FactionDef defName；普通建筑为 null。</summary>
        public string anchorConfig;

        /// <summary>以下扩展字段仅用于城市废墟（AUR）布局或导出的扩展蓝图（默认值表示不覆盖物品默认属性）：</summary>
        public int count;
        public int hitPoints;
        public int quality = -1;
        public float growth = -1f;
        public float storedEnergy;
        public string colorDefName;

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref stuffDefName, "stuffDefName");
            Scribe_Values.Look(ref offset, "offset");
            Scribe_Values.Look(ref rot, "rot", 0);
            Scribe_Values.Look(ref anchorConfig, "anchorConfig");
            Scribe_Values.Look(ref count, "count", 0);
            Scribe_Values.Look(ref hitPoints, "hitPoints", 0);
            Scribe_Values.Look(ref quality, "quality", -1);
            Scribe_Values.Look(ref growth, "growth", -1f);
            Scribe_Values.Look(ref storedEnergy, "storedEnergy", 0f);
            Scribe_Values.Look(ref colorDefName, "colorDefName");
        }
    }

    /// <summary>一组同类格坐标集合（城市废墟扩展蓝图的地形或屋顶组，坐标相对布局左下角）。</summary>
    public class DungeonBlueprintCellGroup : IExposable
    {
        public string defName;
        public List<IntVec3> cells = new List<IntVec3>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Collections.Look(ref cells, "cells", LookMode.Value);
            if (cells == null)
                cells = new List<IntVec3>();
        }
    }

    /// <summary>
    /// 副本蓝图（跨存档全局，存 MMTSettings）：框选保存的玩家布局。
    /// enabledSiteParts 为副本类型开关（SitePartDef defName）——只有勾选的据点类型才能随机选用本蓝图。
    /// </summary>
    public class DungeonBlueprint : IExposable
    {
        /// <summary>蓝图名（唯一键）。</summary>
        public string name = "";

        /// <summary>选区尺寸（格）。</summary>
        public int width;

        public int height;

        /// <summary>建筑条目。</summary>
        public List<DungeonBlueprintEntry> entries = new List<DungeonBlueprintEntry>();

        /// <summary>副本类型开关：启用本蓝图的据点 SitePartDef defName 列表（空 = 不被任何据点选用）。</summary>
        public List<string> enabledSiteParts = new List<string>();

        /// <summary>档位开关：启用本蓝图的扫描档位（1-5；默认全档）。</summary>
        public List<int> enabledTiers = new List<int> { 1, 2, 3, 4, 5 };

        /// <summary>扩展蓝图地形/屋顶组与来源（layoutSource="aur" 或含地形/屋顶组时走增强盖章，含地形铺设与跨层剥离）。</summary>
        public List<DungeonBlueprintCellGroup> terrainGroups;
        public List<DungeonBlueprintCellGroup> roofGroups;
        public string layoutSource = "player";
        public string sourceLayoutName;
        public string label;

        /// <summary>是否走增强盖章（铺设地形/屋顶并剥离 AUR 跨层结构与原生箱子）。</summary>
        public bool UsesExtendedStamp
        {
            get
            {
                return layoutSource == "aur"
                    || (terrainGroups != null && terrainGroups.Count > 0)
                    || (roofGroups != null && roofGroups.Count > 0);
            }
        }

        // —— 运行时缓存（不存档） ——
        private Texture2D thumbnail;

        public void ExposeData()
        {
            Scribe_Values.Look(ref name, "name", "");
            Scribe_Values.Look(ref width, "width", 0);
            Scribe_Values.Look(ref height, "height", 0);
            Scribe_Collections.Look(ref entries, "entries", LookMode.Deep);
            Scribe_Collections.Look(ref enabledSiteParts, "enabledSiteParts", LookMode.Value);
            Scribe_Collections.Look(ref enabledTiers, "enabledTiers", LookMode.Value);
            Scribe_Collections.Look(ref terrainGroups, "terrainGroups", LookMode.Deep);
            Scribe_Collections.Look(ref roofGroups, "roofGroups", LookMode.Deep);
            Scribe_Values.Look(ref layoutSource, "layoutSource", "player");
            Scribe_Values.Look(ref sourceLayoutName, "sourceLayoutName");
            Scribe_Values.Look(ref label, "label");
            if (entries == null)
                entries = new List<DungeonBlueprintEntry>();
            if (enabledSiteParts == null)
                enabledSiteParts = new List<string>();
            if (enabledTiers == null || enabledTiers.Count == 0)
                enabledTiers = new List<int> { 1, 2, 3, 4, 5 }; // 旧存档蓝图默认全档
            // 五档扩展迁移：旧版"全档"（恰好 {1,2,3}）自动补 IV/V；玩家手动勾过的部分档不动
            else if (enabledTiers.Count == 3 && enabledTiers.Contains(1)
                && enabledTiers.Contains(2) && enabledTiers.Contains(3))
            {
                enabledTiers.Add(4);
                enabledTiers.Add(5);
            }
        }

        /// <summary>本蓝图是否启用某据点类型。</summary>
        public bool EnabledFor(string sitePartDefName)
        {
            return sitePartDefName != null && enabledSiteParts.Contains(sitePartDefName);
        }

        public void SetEnabled(string sitePartDefName, bool on)
        {
            if (sitePartDefName.NullOrEmpty())
                return;
            if (on && !enabledSiteParts.Contains(sitePartDefName))
                enabledSiteParts.Add(sitePartDefName);
            else if (!on)
                enabledSiteParts.Remove(sitePartDefName);
        }

        /// <summary>本蓝图是否启用某档位（1-3）。</summary>
        public bool EnabledAtTier(int tier)
        {
            return enabledTiers.Contains(tier);
        }

        public void SetTierEnabled(int tier, bool on)
        {
            if (on && !enabledTiers.Contains(tier))
                enabledTiers.Add(tier);
            else if (!on)
                enabledTiers.Remove(tier);
        }

        /// <summary>缩小截图：用各建筑 uiIcon 真实贴图按 footprint 合成（含朝向旋转与材质着色），取不到贴图回退类别色块；缓存一次。</summary>
        public Texture2D GetThumbnail()
        {
            if (thumbnail != null)
                return thumbnail;
            int w = Mathf.Max(1, width);
            int h = Mathf.Max(1, height);
            int px = Mathf.Clamp(160 / Mathf.Max(w, h), 1, 4);
            Texture2D tex = new Texture2D(w * px, h * px, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[tex.width * tex.height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(20, 24, 32, 160);
            // 扩展蓝图（城市废墟）：先按地形组填底色，避免大图全黑底看不清
            if (terrainGroups != null)
            {
                for (int g = 0; g < terrainGroups.Count; g++)
                {
                    DungeonBlueprintCellGroup group = terrainGroups[g];
                    if (group == null || group.cells == null)
                        continue;
                    TerrainDef td = DefDatabase<TerrainDef>.GetNamedSilentFail(group.defName);
                    Color32 bg = td != null
                        ? new Color32((byte)(Mathf.Clamp01(td.color.r) * 255f), (byte)(Mathf.Clamp01(td.color.g) * 255f),
                            (byte)(Mathf.Clamp01(td.color.b) * 255f), 255)
                        : new Color32(52, 56, 60, 255);
                    for (int c = 0; c < group.cells.Count; c++)
                    {
                        IntVec3 off = group.cells[c];
                        for (int dx = 0; dx < px; dx++)
                        {
                            for (int dz = 0; dz < px; dz++)
                            {
                                int x = off.x * px + dx;
                                int y = off.z * px + dz;
                                if (x >= 0 && x < tex.width && y >= 0 && y < tex.height)
                                    pixels[y * tex.width + x] = bg;
                            }
                        }
                    }
                }
            }
            // 先画满格墙/地板类垫底，再画门/炮塔/设备，避免压盖
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    DungeonBlueprintEntry e = entries[i];
                    if (e == null || e.offset.x < 0 || e.offset.x >= w || e.offset.z < 0 || e.offset.z >= h)
                        continue;
                    ThingDef d = e.defName.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(e.defName);
                    bool fullFill = d != null && d.Fillage == FillCategory.Full;
                    if ((pass == 0) != fullFill)
                        continue;
                    if (d == null || d.uiIcon == null || !TryBlitIcon(pixels, tex.width, tex.height, e, d, px))
                        FillCell(pixels, tex.width, tex.height, e, px, EntryColor(e));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false);
            thumbnail = tex;
            return thumbnail;
        }

        /// <summary>回退：单格类别色块。</summary>
        private static void FillCell(Color32[] pixels, int texW, int texH, DungeonBlueprintEntry e, int px, Color32 color)
        {
            for (int dx = 0; dx < px; dx++)
            {
                for (int dz = 0; dz < px; dz++)
                {
                    int x = e.offset.x * px + dx;
                    int y = e.offset.z * px + dz;
                    if (x < texW && y < texH)
                        pixels[y * texW + x] = color;
                }
            }
        }

        /// <summary>
        /// 把建筑 uiIcon 按实际 footprint（GenAdj.OccupiedRect，含东西朝向宽高互换）双线性缩放+旋转 alpha 混合进画布。
        /// 图标统一朝南：东=逆时针90°、西=顺时针90°、北=180°（uv 变换实现）。失败返回 false 走色块回退。
        /// </summary>
        private static bool TryBlitIcon(Color32[] pixels, int texW, int texH, DungeonBlueprintEntry e, ThingDef d, int px)
        {
            Texture2D src;
            Color32[] srcPx;
            try
            {
                src = d.uiIcon;
                if (src == null || src.width < 2 || src.height < 2)
                    return false;
                srcPx = src.GetPixels32();
            }
            catch
            {
                return false; // 贴图 CPU 不可读
            }
            if (srcPx == null || srcPx.Length != src.width * src.height)
                return false;
            // 材质着色（木制/石制等按 stuff 颜色乘算）
            Color tint = Color.white;
            if (!e.stuffDefName.NullOrEmpty())
            {
                ThingDef stuff = DefDatabase<ThingDef>.GetNamedSilentFail(e.stuffDefName);
                if (stuff != null && stuff.stuffProps != null)
                    tint = stuff.stuffProps.color;
            }
            CellRect rect = GenAdj.OccupiedRect(e.offset, new Rot4(e.rot), d.size);
            int dx0 = rect.minX * px, dy0 = rect.minZ * px;
            int dw = rect.Width * px, dh = rect.Height * px;
            int rot = e.rot & 3;
            for (int dy = 0; dy < dh; dy++)
            {
                int y = dy0 + dy;
                if (y < 0 || y >= texH)
                    continue;
                float v = (dy + 0.5f) / dh;
                for (int dx = 0; dx < dw; dx++)
                {
                    int x = dx0 + dx;
                    if (x < 0 || x >= texW)
                        continue;
                    float u = (dx + 0.5f) / dw;
                    // 朝向 uv 变换（图标朝南为基准）
                    float su, sv;
                    switch (rot)
                    {
                        case 1: su = v; sv = 1f - u; break;        // 东
                        case 3: su = 1f - v; sv = u; break;        // 西
                        case 0: su = 1f - u; sv = 1f - v; break;   // 北
                        default: su = u; sv = v; break;            // 南
                    }
                    int sx = Mathf.Clamp((int)(su * src.width), 0, src.width - 1);
                    int sy = Mathf.Clamp((int)(sv * src.height), 0, src.height - 1);
                    Color32 sp = srcPx[sy * src.width + sx];
                    if (sp.a < 8)
                        continue;
                    // 着色 + alpha 混合
                    float a = sp.a / 255f;
                    Color32 dp = pixels[y * texW + x];
                    pixels[y * texW + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Lerp(dp.r, sp.r * tint.r, a)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(dp.g, sp.g * tint.g, a)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(dp.b, sp.b * tint.b, a)),
                        (byte)Mathf.Max(dp.a, sp.a));
                }
            }
            return true;
        }

        private static Color32 EntryColor(DungeonBlueprintEntry e)
        {
            ThingDef d = e.defName.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(e.defName);
            if (d == null)
                return new Color32(128, 128, 128, 255);
            CompProperties_DungeonAnchor anchorProps = d.GetCompProperties<CompProperties_DungeonAnchor>();
            if (anchorProps != null)
            {
                // 锚点：Boss 锚点紫红，守卫锚点青绿
                return anchorProps.kind == DungeonAnchorKind.Boss
                    ? new Color32(210, 90, 220, 255)
                    : new Color32(80, 210, 160, 255);
            }
            if (d.building != null && d.building.turretGunDef != null)
                return new Color32(220, 80, 60, 255); // 炮塔：红
            if (typeof(Building_Door).IsAssignableFrom(d.thingClass))
                return new Color32(230, 200, 80, 255); // 门：黄
            if (d.Fillage == FillCategory.Full)
                return new Color32(200, 200, 205, 255); // 墙/满格：浅灰
            if (d.HasComp(typeof(CompPowerTrader)))
                return new Color32(240, 150, 60, 255); // 用电设备：橙
            return new Color32(120, 150, 200, 255); // 其它：蓝灰
        }
    }

    /// <summary>蓝图存取（MMTSettings 全局，跨存档）。</summary>
    public static class DungeonBlueprintStore
    {
        public static List<DungeonBlueprint> All
        {
            get
            {
                if (MMTSettings.Instance != null)
                    return MMTSettings.Instance.dungeonBlueprints;
                return new List<DungeonBlueprint>();
            }
        }

        public static DungeonBlueprint Find(string name)
        {
            if (name.NullOrEmpty())
                return null;
            List<DungeonBlueprint> all = All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].name == name)
                    return all[i];
            }
            return null;
        }

        /// <summary>新增或同名覆盖，并立即落盘。</summary>
        public static void AddOrReplace(DungeonBlueprint bp)
        {
            if (bp == null || MMTSettings.Instance == null)
                return;
            Remove(bp.name, false);
            MMTSettings.Instance.dungeonBlueprints.Add(bp);
            InvalidatePickCache();
            MMTSettings.Instance.Write();
        }

        public static void Remove(string name, bool save = true)
        {
            if (MMTSettings.Instance == null)
                return;
            MMTSettings.Instance.dungeonBlueprints.RemoveAll(b => b == null || b.name == name);
            InvalidatePickCache();
            if (save)
                MMTSettings.Instance.Write();
        }

        // 可选蓝图缓存：蓝图集合只在设置面板/保存时变化，生成侧每次据点最多算一次
        private static readonly Dictionary<string, List<DungeonBlueprint>> pickCache =
            new Dictionary<string, List<DungeonBlueprint>>();

        private static int pickCacheCount = -1;

        /// <summary>使蓝图选用缓存失效（增删蓝图/切换类型开关后调用）。</summary>
        public static void InvalidatePickCache()
        {
            pickCacheCount = -1;
            pickCache.Clear();
        }

        // 副本类据点类型缓存（带 DungeonLayoutExtension 的 SitePartDef；Def 库加载后不变）
        private static List<SitePartDef> dungeonSiteParts;

        /// <summary>全部支持蓝图的据点类型（设置面板类型开关列表用）。</summary>
        public static List<SitePartDef> DungeonSiteParts
        {
            get
            {
                if (dungeonSiteParts == null)
                {
                    dungeonSiteParts = new List<SitePartDef>();
                    foreach (SitePartDef d in DefDatabase<SitePartDef>.AllDefsListForReading)
                    {
                        if (d.GetModExtension<DungeonLayoutExtension>() != null)
                            dungeonSiteParts.Add(d);
                    }
                }
                return dungeonSiteParts;
            }
        }

        /// <summary>为据点类型 + 档位随机抽一张已启用的蓝图（无可用返回 null，调用方走程序化布局兜底）。</summary>
        public static DungeonBlueprint PickFor(SitePartDef sitePart, int tier)
        {
            return PickFor(sitePart, tier, new IntVec3(0, 0, 0));
        }

        /// <summary>
        /// 为据点类型 + 档位 + 地图尺寸随机抽一张蓝图：现场合并玩家蓝图与 AUR 城市废墟内存布局（不走缓存，开关立即生效）。
        /// AUR 布局仅在软桥激活、据点开启 useUrbanRuinsMap、总开关开启（非城市废墟还需开启替换其它副本开关）时并入。
        /// </summary>
        public static DungeonBlueprint PickFor(SitePartDef sitePart, int tier, IntVec3 mapSize)
        {
            if (sitePart == null)
                return null;
            DungeonLayoutExtension layout = sitePart.GetModExtension<DungeonLayoutExtension>();
            int margin = layout != null ? Mathf.Max(0, layout.urbanRuinsMargin) : 8;
            List<DungeonBlueprint> candidates = new List<DungeonBlueprint>();
            List<DungeonBlueprint> all = All;
            for (int i = 0; i < all.Count; i++)
            {
                DungeonBlueprint bp = all[i];
                if (bp != null && (bp.entries.Count > 0 || bp.UsesExtendedStamp)
                    && bp.EnabledFor(sitePart.defName) && bp.EnabledAtTier(tier)
                    && FitsMap(bp, mapSize, margin))
                    candidates.Add(bp);
            }
            MMTSettings s = MMTSettings.Instance;
            bool bridgeOn = s == null || s.urbanRuinsBridgeEnabled;
            bool allowAur = bridgeOn && layout != null && layout.useUrbanRuinsMap;
            if (allowAur && sitePart.defName != "MMT_SitePart_UrbanRuins")
                allowAur = s == null || s.urbanRuinsReplaceExistingDungeons;
            if (allowAur && DungeonUrbanRuinsBridge.IsAurActive)
            {
                List<DungeonBlueprint> aur = DungeonUrbanRuinsBridge.GetEnabledLayouts();
                for (int i = 0; i < aur.Count; i++)
                {
                    DungeonBlueprint bp = aur[i];
                    if (bp != null && bp.EnabledAtTier(tier) && FitsMap(bp, mapSize, margin))
                        candidates.Add(bp);
                }
            }
            return candidates.Count > 0 ? candidates.RandomElement() : null;
        }

        /// <summary>蓝图是否装得下地图（四边留 margin 边距；mapSize.x ≤ 0 表示不限尺寸）。</summary>
        private static bool FitsMap(DungeonBlueprint bp, IntVec3 mapSize, int margin)
        {
            if (mapSize.x <= 0 || mapSize.z <= 0)
                return true;
            return bp.width <= mapSize.x - 2 * margin && bp.height <= mapSize.z - 2 * margin;
        }

        /// <summary>把 AUR 内存布局导出为玩家可勾选/可改类型的蓝图（深拷贝并落盘，重名自动加序号）。</summary>
        public static DungeonBlueprint ExportFromLayout(DungeonBlueprint memoryBp, string displayName, string defaultSitePartDefName)
        {
            if (memoryBp == null || MMTSettings.Instance == null)
                return null;
            string baseName = "城市废墟-" + (memoryBp.sourceLayoutName.NullOrEmpty() ? "Layout" : memoryBp.sourceLayoutName);
            string name = baseName;
            for (int i = 2; Find(name) != null; i++)
                name = baseName + "-" + i;

            DungeonBlueprint copy = new DungeonBlueprint
            {
                name = name,
                label = displayName,
                width = memoryBp.width,
                height = memoryBp.height,
                layoutSource = memoryBp.layoutSource ?? "aur",
                sourceLayoutName = memoryBp.sourceLayoutName,
                enabledSiteParts = new List<string> { defaultSitePartDefName.NullOrEmpty() ? "MMT_SitePart_UrbanRuins" : defaultSitePartDefName },
                enabledTiers = new List<int> { 1, 2, 3, 4, 5 },
                entries = new List<DungeonBlueprintEntry>(),
            };
            for (int i = 0; i < memoryBp.entries.Count; i++)
            {
                DungeonBlueprintEntry e = memoryBp.entries[i];
                if (e == null)
                    continue;
                copy.entries.Add(new DungeonBlueprintEntry
                {
                    defName = e.defName,
                    stuffDefName = e.stuffDefName,
                    offset = e.offset,
                    rot = e.rot,
                    anchorConfig = e.anchorConfig,
                    count = e.count,
                    hitPoints = e.hitPoints,
                    quality = e.quality,
                    growth = e.growth,
                    storedEnergy = e.storedEnergy,
                    colorDefName = e.colorDefName,
                });
            }
            if (memoryBp.terrainGroups != null)
            {
                copy.terrainGroups = new List<DungeonBlueprintCellGroup>();
                for (int i = 0; i < memoryBp.terrainGroups.Count; i++)
                {
                    DungeonBlueprintCellGroup g = memoryBp.terrainGroups[i];
                    if (g != null)
                        copy.terrainGroups.Add(new DungeonBlueprintCellGroup
                        {
                            defName = g.defName,
                            cells = new List<IntVec3>(g.cells ?? new List<IntVec3>()),
                        });
                }
            }
            if (memoryBp.roofGroups != null)
            {
                copy.roofGroups = new List<DungeonBlueprintCellGroup>();
                for (int i = 0; i < memoryBp.roofGroups.Count; i++)
                {
                    DungeonBlueprintCellGroup g = memoryBp.roofGroups[i];
                    if (g != null)
                        copy.roofGroups.Add(new DungeonBlueprintCellGroup
                        {
                            defName = g.defName,
                            cells = new List<IntVec3>(g.cells ?? new List<IntVec3>()),
                        });
                }
            }
            AddOrReplace(copy);
            return copy;
        }
    }

    /// <summary>
    /// 蓝图保存设计器（建筑师菜单"副本蓝图"分类，DesignationCategoryDef.specialDesignatorClasses 挂载）：
    /// 框选矩形 → 捕捉矩形内全部已建成建筑（排除 Frame/未建成蓝图）→ 命名存入全局设置。
    /// </summary>
    public class Designator_SaveDungeonBlueprint : Designator
    {
        /// <summary>单边尺寸上限（防误框全图）。</summary>
        public const int MaxEdge = 40;

        public Designator_SaveDungeonBlueprint()
        {
            defaultLabel = "保存为副本蓝图";
            defaultDesc = "框选一片区域，把其中的墙/门/炮塔/建筑保存为副本蓝图。\n\n保存后在 Mod 设置【副本蓝图】中勾选启用的据点类型（试炼场/职业圣殿/Boss 巢穴等），该类型据点生成时会随机选用已启用的蓝图布局，敌人仍按威胁点动态生成。";
            icon = ContentFinder<Texture2D>.Get("UI/Designators/MMT_BlueprintSave");
            soundDragSustain = SoundDefOf.Designate_DragStandard;
            soundDragChanged = SoundDefOf.Designate_DragStandard_Changed;
            soundSucceeded = SoundDefOf.Designate_ZoneAdd;
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 c)
        {
            return c.InBounds(Map);
        }

        /// <summary>1.7 拖拽形状由 DrawStyleCategory 决定：实心矩形框选（不声明则单击直接走 DesignateSingleCell 且拖框无高亮）。</summary>
        public override DrawStyleCategoryDef DrawStyleCategory
        {
            get { return DefDatabase<DrawStyleCategoryDef>.GetNamed("FilledRectangle"); }
        }

        // 1.7 基类 DesignateSingleCell 直接抛 NotImplementedException；DrawStyle 失效时的兜底
        public override void DesignateSingleCell(IntVec3 c)
        {
            DesignateMultiCell(Gen.YieldSingle(c));
        }

        public override void DesignateMultiCell(IEnumerable<IntVec3> cells)
        {
            // 框选矩形归一化
            IntVec3 min = new IntVec3(int.MaxValue, 0, int.MaxValue);
            IntVec3 max = new IntVec3(int.MinValue, 0, int.MinValue);
            int cellCount = 0;
            foreach (IntVec3 c in cells)
            {
                if (!c.InBounds(Map))
                    continue;
                cellCount++;
                if (c.x < min.x) min.x = c.x;
                if (c.z < min.z) min.z = c.z;
                if (c.x > max.x) max.x = c.x;
                if (c.z > max.z) max.z = c.z;
            }
            if (cellCount == 0)
                return;
            int w = max.x - min.x + 1;
            int h = max.z - min.z + 1;
            int maxEdge = Mathf.Clamp(MMTSettings.Instance != null ? MMTSettings.Instance.dungeonBlueprintMaxEdge : MaxEdge, 20, 250);
            if (w > maxEdge || h > maxEdge)
            {
                Messages.Message("蓝图选区过大（单边最多 " + maxEdge + " 格，可在 MMT 设置【城市废墟布局库】调整）", MessageTypeDefOf.RejectInput, false);
                return;
            }
            // 捕捉已建成建筑（多格建筑只记其 Position 一次）
            DungeonBlueprint bp = new DungeonBlueprint { width = w, height = h };
            HashSet<Thing> seen = new HashSet<Thing>();
            for (int x = min.x; x <= max.x; x++)
            {
                for (int z = min.z; z <= max.z; z++)
                {
                    List<Thing> things = Map.thingGrid.ThingsListAtFast(new IntVec3(x, 0, z));
                    for (int i = 0; i < things.Count; i++)
                    {
                        Thing t = things[i];
                        if (!(t is Building) || t is Frame || t is Blueprint || t.Position.x != x || t.Position.z != z)
                            continue;
                        if (!seen.Add(t))
                            continue;
                        CompDungeonAnchor anchor = t.TryGetComp<CompDungeonAnchor>();
                        bp.entries.Add(new DungeonBlueprintEntry
                        {
                            defName = t.def.defName,
                            stuffDefName = t.Stuff != null ? t.Stuff.defName : null,
                            offset = new IntVec3(t.Position.x - min.x, 0, t.Position.z - min.z),
                            rot = t.Rotation.AsInt,
                            anchorConfig = anchor != null ? anchor.config : null,
                        });
                    }
                }
            }
            if (bp.entries.Count == 0)
            {
                Messages.Message("选区内没有可保存的建筑（未建成的框架/蓝图不计）", MessageTypeDefOf.RejectInput, false);
                return;
            }
            Find.WindowStack.Add(new Dialog_NameDungeonBlueprint(bp));
        }
    }

    /// <summary>蓝图命名弹窗：重名时确认覆盖。</summary>
    public class Dialog_NameDungeonBlueprint : Window
    {
        private readonly DungeonBlueprint blueprint;
        private string name = "";

        public Dialog_NameDungeonBlueprint(DungeonBlueprint blueprint)
        {
            this.blueprint = blueprint;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = true;
        }

        public override Vector2 InitialSize
        {
            get { return new Vector2(560f, 220f); }
        }

        public override void DoWindowContents(Rect inRect)
        {
            // 右侧：选区缩略图预览（炮塔红/门黄/墙灰/用电橙/锚点紫青）
            float previewSize = Mathf.Min(160f, inRect.height);
            Rect previewOuter = new Rect(inRect.xMax - previewSize, inRect.y, previewSize, previewSize);
            Widgets.DrawBoxSolid(previewOuter, new Color(0.08f, 0.09f, 0.12f, 0.9f));
            Widgets.DrawBox(previewOuter);
            Rect previewInner = previewOuter.ContractedBy(4f);
            // 按宽高比居中适配，避免 ScaleToFit 贴边变形看不清
            float aspect = blueprint.height > 0 ? (float)blueprint.width / blueprint.height : 1f;
            Rect thumb;
            if (aspect >= 1f)
                thumb = new Rect(previewInner.x, previewInner.y + (previewInner.height - previewInner.width / aspect) / 2f,
                    previewInner.width, previewInner.width / aspect);
            else
                thumb = new Rect(previewInner.x + (previewInner.width - previewInner.height * aspect) / 2f, previewInner.y,
                    previewInner.height * aspect, previewInner.height);
            GUI.DrawTexture(thumb, blueprint.GetThumbnail(), ScaleMode.StretchToFill, true);

            // 左侧：命名与按钮
            Rect left = new Rect(inRect.x, inRect.y, inRect.width - previewSize - 12f, inRect.height);
            Listing_Standard list = new Listing_Standard();
            list.Begin(left);
            list.Label("蓝图名称（" + blueprint.width + "×" + blueprint.height + "，"
                + blueprint.entries.Count + " 座建筑）：");
            name = Widgets.TextField(list.GetRect(28f), name);
            list.Gap();
            Rect row = list.GetRect(30f);
            if (Widgets.ButtonText(row.LeftHalf(), "保存") && !name.NullOrEmpty())
            {
                blueprint.name = name.Trim();
                if (blueprint.name.Length == 0)
                    return;
                if (DungeonBlueprintStore.Find(blueprint.name) != null)
                {
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "已存在同名蓝图「" + blueprint.name + "」，覆盖？", DoSave));
                }
                else
                {
                    DoSave();
                }
            }
            if (Widgets.ButtonText(row.RightHalf(), "取消"))
                Close();
            list.End();
        }

        private void DoSave()
        {
            DungeonBlueprintStore.AddOrReplace(blueprint);
            Messages.Message("副本蓝图「" + blueprint.name + "」已保存（" + blueprint.entries.Count
                + " 座建筑）。请到 Mod 设置【副本蓝图】勾选启用的据点类型。",
                MessageTypeDefOf.PositiveEvent, false);
            Close();
        }
    }
}
