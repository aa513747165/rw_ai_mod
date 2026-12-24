using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Ancient urban ruins（packageId XMB.AncientUrbanrUins.MO，命名空间 AncientMarket_Libraray）可选软依赖桥。
    /// 纯反射读取 CustomMapDataDef 的静态地图图纸转为内存扩展蓝图，不打 AUR 补丁、不改 AUR 文件、
    /// 不引用 AUR 程序集类型；AUR 原生任务/Site/跨层 PocketMap/市场装备逻辑完全不变。
    /// 副本内只使用地图：剥离跨层传送门与物料电梯、跳过 AUR 原生 Lootbox（原位改投 MMT 奖励）、
    /// 忽略 AUR faction 与 pawns（守卫/Boss/奖励全部由 MMT 副本链路负责）。
    /// </summary>
    public static class DungeonUrbanRuinsBridge
    {
        public const string PackageId = "XMB.AncientUrbanrUins.MO";
        public const string AURAssemblyName = "AncientMarket_Libraray";
        public const string MapDataTypeFullName = "AncientMarket_Libraray.CustomMapDataDef";
        public const string LootboxTypeFullName = "AncientMarket_Libraray.Lootbox";

        private const BindingFlags FieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static Type aurMapDataType;
        private static List<DungeonBlueprint> cachedLayouts;
        private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> fieldCache =
            new Dictionary<Type, Dictionary<string, FieldInfo>>();
        private static FieldInfo batteryStoredEnergyField;

        /// <summary>AUR 是否已激活且地图数据类型/Def 可用（未装或禁用 AUR 时恒 false，零副作用）。</summary>
        public static bool IsAurActive
        {
            get
            {
                if (ModLister.GetActiveModWithIdentifier(PackageId) == null)
                    return false;
                Type t = FindMapDataType();
                if (t == null)
                    return false;
                return GetAllDefsForType(t) != null;
            }
        }

        private static Type FindMapDataType()
        {
            if (aurMapDataType != null)
                return aurMapDataType;
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                if (asms[i] == null || asms[i].GetName().Name != AURAssemblyName)
                    continue;
                aurMapDataType = asms[i].GetType(MapDataTypeFullName, false);
                break;
            }
            if (aurMapDataType == null)
                return null;
            return aurMapDataType;
        }

        private static IEnumerable GetAllDefsForType(Type defType)
        {
            try
            {
                Type dbType = typeof(DefDatabase<>).MakeGenericType(defType);
                PropertyInfo prop = dbType.GetProperty("AllDefsListForReading",
                    BindingFlags.Public | BindingFlags.Static);
                return prop != null ? prop.GetValue(null, null) as IEnumerable : null;
            }
            catch (Exception e)
            {
                Log.Warning("[MMT] 城市废墟桥读取 AUR 布局列表失败：" + e.Message);
                return null;
            }
        }

        private static FieldInfo GetFieldCached(Type type, string name)
        {
            if (type == null || name == null)
                return null;
            Dictionary<string, FieldInfo> map;
            if (!fieldCache.TryGetValue(type, out map))
            {
                map = new Dictionary<string, FieldInfo>();
                fieldCache[type] = map;
            }
            FieldInfo fi;
            if (map.TryGetValue(name, out fi))
                return fi;
            for (Type t = type; t != null && fi == null; t = t.BaseType)
                fi = t.GetField(name, FieldFlags);
            map[name] = fi;
            return fi;
        }

        private static object GetMember(object obj, string name)
        {
            return obj == null ? null : GetFieldCached(obj.GetType(), name)?.GetValue(obj);
        }

        private static string GetStringMember(object obj, string name)
        {
            return GetMember(obj, name) as string;
        }

        private static int GetIntMember(object obj, string name, int fallback = 0)
        {
            object v = GetMember(obj, name);
            if (v == null)
                return fallback;
            try { return Convert.ToInt32(v); } catch { return fallback; }
        }

        private static float GetFloatMember(object obj, string name, float fallback = 0f)
        {
            object v = GetMember(obj, name);
            if (v == null)
                return fallback;
            try { return Convert.ToSingle(v); } catch { return fallback; }
        }

        /// <summary>全部 AUR 布局（进程内惰性构建一次，按 AUR defName 稳定排序；不写入全局设置）。</summary>
        public static List<DungeonBlueprint> GetLayouts()
        {
            if (cachedLayouts != null)
                return cachedLayouts;
            cachedLayouts = new List<DungeonBlueprint>();
            if (!IsAurActive)
                return cachedLayouts;
            Type mapType = FindMapDataType();
            IEnumerable defs = GetAllDefsForType(mapType);
            if (defs == null)
                return cachedLayouts;
            foreach (object defObj in defs)
            {
                Def def = defObj as Def;
                if (def == null || !mapType.IsAssignableFrom(defObj.GetType()))
                    continue;
                DungeonBlueprint bp = ConvertLayout(defObj, def.defName);
                if (bp != null)
                    cachedLayouts.Add(bp);
            }
            cachedLayouts.Sort((a, b) => string.CompareOrdinal(a.sourceLayoutName, b.sourceLayoutName));
            Log.Message("[MMT] 城市废墟桥已加载 AUR 布局 " + cachedLayouts.Count + " 张（软依赖，不改 AUR 原逻辑）");
            return cachedLayouts;
        }

        /// <summary>未被玩家在设置面板单独禁用的 AUR 布局。</summary>
        public static List<DungeonBlueprint> GetEnabledLayouts()
        {
            List<DungeonBlueprint> all = GetLayouts();
            MMTSettings s = MMTSettings.Instance;
            if (s == null || s.urbanRuinsDisabledLayouts == null || s.urbanRuinsDisabledLayouts.Count == 0)
                return new List<DungeonBlueprint>(all);
            HashSet<string> disabled = new HashSet<string>(s.urbanRuinsDisabledLayouts);
            List<DungeonBlueprint> result = new List<DungeonBlueprint>(all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && !disabled.Contains(all[i].sourceLayoutName))
                    result.Add(all[i]);
            }
            return result;
        }

        private static DungeonBlueprint ConvertLayout(object defObj, string defName)
        {
            IntVec3 size = new IntVec3(0, 1, 0);
            object sizeObj = GetMember(defObj, "size");
            if (sizeObj is IntVec3 sv)
                size = sv;
            if (size.x <= 0 || size.z <= 0)
                return null;

            string label = (defObj as Def)?.label;
            DungeonBlueprint bp = new DungeonBlueprint
            {
                name = "AUR:" + defName,
                label = label.NullOrEmpty() ? defName : label,
                width = size.x,
                height = size.z,
                layoutSource = "aur",
                sourceLayoutName = defName,
                enabledTiers = new List<int> { 1, 2, 3, 4, 5 },
                terrainGroups = new List<DungeonBlueprintCellGroup>(),
                roofGroups = new List<DungeonBlueprintCellGroup>(),
            };

            ConvertCellGroups(GetMember(defObj, "terrains"), bp.terrainGroups);
            ConvertCellGroups(GetMember(defObj, "roofs"), bp.roofGroups);

            IEnumerable thingDatas = GetMember(defObj, "thingDatas") as IEnumerable;
            if (thingDatas != null)
            {
                foreach (object td in thingDatas)
                {
                    if (td == null)
                        continue;
                    string thingDefName = GetStringMember(td, "def");
                    if (thingDefName.NullOrEmpty())
                        continue;
                    List<IntVec3> positions = new List<IntVec3>();
                    if (GetMember(td, "allPositions") is IEnumerable allPos)
                    {
                        foreach (object p in allPos)
                        {
                            if (p is IntVec3 iv)
                                positions.Add(iv);
                        }
                    }
                    if (positions.Count == 0 && GetMember(td, "position") is IntVec3 single)
                        positions.Add(single);
                    if (positions.Count == 0)
                        continue;

                    int rot = 0;
                    object rotObj = GetMember(td, "rotation");
                    if (rotObj is Rot4 r4)
                        rot = r4.AsInt;
                    string stuff = GetStringMember(td, "stuff");
                    int hitPoint = GetIntMember(td, "hitPoint", 0);
                    int count = GetIntMember(td, "count", 0);
                    float growth = GetFloatMember(td, "growth", 0f);
                    float storedEnergy = GetFloatMember(td, "storedEnergy", 0f);
                    int quality = GetIntMember(td, "quality", 0);
                    ColorDef colorDef = GetMember(td, "colorDef") as ColorDef;
                    string colorDefName = colorDef != null ? colorDef.defName : null;

                    for (int i = 0; i < positions.Count; i++)
                    {
                        IntVec3 pos = positions[i];
                        bp.entries.Add(new DungeonBlueprintEntry
                        {
                            defName = thingDefName,
                            stuffDefName = stuff,
                            offset = new IntVec3(pos.x, 0, pos.z),
                            rot = rot,
                            count = count,
                            hitPoints = hitPoint,
                            quality = quality > 0 ? quality : -1,
                            growth = growth > 0f ? growth : -1f,
                            storedEnergy = storedEnergy,
                            colorDefName = colorDefName,
                        });
                    }
                }
            }
            return bp;
        }

        private static void ConvertCellGroups(object dictObj, List<DungeonBlueprintCellGroup> target)
        {
            if (!(dictObj is IDictionary dict))
                return;
            foreach (DictionaryEntry de in dict)
            {
                string defName = de.Key as string ?? (de.Key as Def)?.defName;
                if (defName.NullOrEmpty() || !(de.Value is IEnumerable cellsObj))
                    continue;
                List<IntVec3> cells = new List<IntVec3>();
                foreach (object c in cellsObj)
                {
                    if (c is IntVec3 iv)
                        cells.Add(new IntVec3(iv.x, 0, iv.z));
                }
                if (cells.Count > 0)
                    target.Add(new DungeonBlueprintCellGroup { defName = defName, cells = cells });
            }
        }

        /// <summary>AUR 原生战利品箱（AncientMarket_Libraray.Lootbox 及其全部子类，含纸箱/贩卖机/打捞点）。</summary>
        public static bool IsAurLootbox(ThingDef bd)
        {
            if (bd == null)
                return false;
            for (Type t = bd.thingClass; t != null; t = t.BaseType)
            {
                if (t.FullName == LootboxTypeFullName)
                    return true;
            }
            return false;
        }

        /// <summary>跨层传送门（MapPortal/PocketMapExit 子类）与物料电梯等必须剥离的结构。</summary>
        public static bool IsCrossLayerPortalOrElevator(ThingDef bd, DungeonLayoutExtension layout)
        {
            if (bd == null)
                return false;
            Type cls = bd.thingClass;
            if (cls != null)
            {
                if (typeof(MapPortal).IsAssignableFrom(cls) || typeof(PocketMapExit).IsAssignableFrom(cls))
                    return true;
                for (Type t = cls; t != null; t = t.BaseType)
                {
                    string full = t.FullName;
                    if (full != null && !layout.urbanRuinsExcludedClassNames.NullOrEmpty()
                        && layout.urbanRuinsExcludedClassNames.Contains(full))
                        return true;
                }
            }
            if (!layout.urbanRuinsExcludedThingDefs.NullOrEmpty()
                && layout.urbanRuinsExcludedThingDefs.Contains(bd.defName))
                return true;
            return false;
        }

        /// <summary>污垢/垃圾前缀或 Filth 类物件跳过。</summary>
        public static bool IsSkipThing(ThingDef bd, DungeonLayoutExtension layout)
        {
            if (bd == null)
                return false;
            if (bd.thingClass != null && typeof(Filth).IsAssignableFrom(bd.thingClass))
                return true;
            if (!layout.urbanRuinsSkipThingPrefixes.NullOrEmpty() && bd.defName != null)
            {
                for (int i = 0; i < layout.urbanRuinsSkipThingPrefixes.Count; i++)
                {
                    string prefix = layout.urbanRuinsSkipThingPrefixes[i];
                    if (!prefix.NullOrEmpty() && bd.defName.StartsWith(prefix, StringComparison.Ordinal))
                        return true;
                }
            }
            return false;
        }

        /// <summary>电池储电回填（CompPowerBattery.storedEnergy 私有字段缓存反射）。</summary>
        public static bool TrySetBatteryEnergy(CompPowerBattery battery, float energy)
        {
            if (battery == null || energy <= 0f)
                return false;
            if (batteryStoredEnergyField == null)
                batteryStoredEnergyField = typeof(CompPowerBattery).GetField("storedEnergy",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (batteryStoredEnergyField == null)
                return false;
            batteryStoredEnergyField.SetValue(battery, Math.Max(0f, energy));
            return true;
        }
    }
}
