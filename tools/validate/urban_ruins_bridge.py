#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""城市废墟（Ancient urban ruins 软联动）静态验证：

- About.xml 只声明 loadAfter 软依赖，不进 modDependencies；
- MMT_SitePart_UrbanRuins 与三个既有副本开启 useUrbanRuinsMap、五档奖励与世界图标齐全；
- 深空扫描 sitePool 条目带 requiredModPackageId 软门控；
- C# 蓝图扩展字段 ExposeData、AUR 反射桥剥离判定、增强盖章分支、设置持久化接线齐全；
- 本机存在 AUR 目录时交叉核对 42 张 CustomMapDataDef 坐标边界与剥离/替换 def 存在性（只读）。
"""
from __future__ import annotations

import re
import xml.etree.ElementTree as ET
from pathlib import Path

from validate_mod import assert_equal, child_text, def_map, fail, parse_xml, require_files

ABOUT_XML = "About/About.xml"
DUNGEON_XML = "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_RpgDungeons.xml"
BUILDING_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Exploration.xml"
BP_CS = "Source/MyModeTest/Quests/DungeonBlueprint.cs"
BRIDGE_CS = "Source/MyModeTest/Quests/DungeonUrbanRuinsBridge.cs"
DUNGEON_CS = "Source/MyModeTest/Quests/Dungeon.cs"
EXPLORATION_CS = "Source/MyModeTest/Quests/Exploration.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"

AUR_PACKAGE_ID = "XMB.AncientUrbanrUins.MO"
AUR_DIR = Path(r"D:\steamcmd\steamapps\workshop\content\294100\3316062206")
URBAN_PART = "MMT_SitePart_UrbanRuins"
ALL_URBAN_PARTS = (
    "MMT_SitePart_TrainingGround",
    "MMT_SitePart_ClassShrine",
    "MMT_SitePart_BossLair",
    URBAN_PART,
)


def _all_mmt_defnames() -> set[str]:
    names: set[str] = set()
    for path in Path("1.7/Defs").rglob("*.xml"):
        for m in re.finditer(r"<defName>(\w+)</defName>", path.read_text(encoding="utf-8")):
            names.add(m.group(1))
    return names


def _check_aur_local(repl_def_name: str) -> None:
    if not AUR_DIR.is_dir():
        print("urban_ruins_bridge: 本机未找到 AUR 目录，跳过本机交叉检查")
        return
    about = ET.parse(AUR_DIR / "About" / "About.xml").getroot()
    pid = (about.findtext("packageId") or "").strip()
    if pid.lower() != AUR_PACKAGE_ID.lower():
        fail(f"AUR packageId 应为 {AUR_PACKAGE_ID}，实际 {pid}")

    def_dir = AUR_DIR / "1.7" / "Defs" / "AncientMarket_Libraray.CustomMapDataDef"
    files = sorted(def_dir.glob("*.xml"))
    if len(files) != 42:
        fail(f"AUR CustomMapDataDef 预期 42 个文件，实际 {len(files)}")

    all_coords_ok = True
    for f in files:
        root = ET.parse(f).getroot()
        nodes = [n for n in root.iter() if n.tag == "CustomMapDataDef"]
        if not nodes:
            nodes = list(root)
        for node in nodes:
            size_txt = node.findtext("size") or ""
            m = re.match(r"^\((\d+),\s*\d+,\s*(\d+)\)$", size_txt.strip())
            if not m:
                fail(f"{f.name} size 非法: {size_txt!r}")
                return
            w, h = int(m.group(1)), int(m.group(2))
            for td in node.findall("thingDatas/li"):
                pos = td.find("position")
                all_pos = td.find("allPositions")
                if (pos is not None) == (all_pos is not None):
                    fail(f"{f.name} position 与 allPositions 必须严格互斥且恰有一个")
                    return
                coords = [pos.text] if pos is not None else [li.text for li in all_pos]
                for c in coords:
                    cm = re.match(r"^\((-?\d+),\s*(-?\d+),\s*(-?\d+)\)$", (c or "").strip())
                    if not cm:
                        all_coords_ok = False
                        break
                    cx, cz = int(cm.group(1)), int(cm.group(3))
                    if not (0 <= cx < w and 0 <= cz < h):
                        all_coords_ok = False
                        break
    if not all_coords_ok:
        fail("AUR 布局存在越界或无法解析的 thingDatas 坐标")

    aur_texts = ""
    for p in (AUR_DIR / "1.7" / "Defs").rglob("*.xml"):
        aur_texts += p.read_text(encoding="utf-8", errors="ignore") + "\n"
    if repl_def_name and f"<defName>{repl_def_name}</defName>" not in aur_texts:
        fail(f"AUR ThingDef 中未找到传送门替换装饰 {repl_def_name}")


def validate_urban_ruins_bridge() -> None:
    require_files([ABOUT_XML, DUNGEON_XML, BUILDING_XML, BP_CS, BRIDGE_CS,
                   DUNGEON_CS, EXPLORATION_CS, SETTINGS_CS, MOD_CS])

    about = parse_xml(ABOUT_XML)
    load_after = [li.text.strip() for li in about.findall("./loadAfter/li") if li.text]
    if AUR_PACKAGE_ID not in load_after:
        fail(f"About.xml loadAfter 缺少 {AUR_PACKAGE_ID}")
    for dep in about.findall("./modDependencies/li"):
        if (dep.findtext("packageId") or "").strip().lower() == AUR_PACKAGE_ID.lower():
            fail(f"{AUR_PACKAGE_ID} 为可选软依赖，不得加入 modDependencies")

    dungeons = def_map(parse_xml(DUNGEON_XML))
    mmt_defs = _all_mmt_defnames()
    for name in ALL_URBAN_PARTS:
        node = dungeons.get(name)
        if node is None:
            fail(f"缺少副本据点 {name}")
            continue
        layout = None
        reward = None
        for li in node.findall("modExtensions/li"):
            cls = li.attrib.get("Class", "")
            if cls.endswith("DungeonLayoutExtension"):
                layout = li
            elif cls.endswith("StockpileRewardExtension"):
                reward = li
        if layout is None or child_text(layout, "useUrbanRuinsMap") != "true":
            fail(f"{name} DungeonLayoutExtension.useUrbanRuinsMap 必须为 true")
        elif child_text(layout, "urbanRuinsPortalReplacementDefName") != "AM_BlockedStairs":
            fail(f"{name} urbanRuinsPortalReplacementDefName 应为 AM_BlockedStairs")

    urban = dungeons.get(URBAN_PART)
    if urban is not None:
        assert_equal(child_text(urban, "workerClass"), "MyModeTest.SitePartWorker_MMT_Dungeon", f"{URBAN_PART} workerClass")
        assert_equal(child_text(urban, "wantsThreatPoints"), "true", f"{URBAN_PART} wantsThreatPoints")
        min_size = child_text(urban, "minMapSize") or ""
        m = re.match(r"^\((\d+),\s*\d+,\s*(\d+)\)$", min_size)
        if not m or int(m.group(1)) < 120 or int(m.group(2)) < 120:
            fail(f"{URBAN_PART} minMapSize 两轴应 ≥120，实际 {min_size!r}")
        for tex_key in ("siteTexture", "expandingIconTexture"):
            tex = child_text(urban, tex_key)
            if not tex or not Path("1.7/Textures/" + tex + ".png").exists():
                fail(f"{URBAN_PART} 缺少世界图标 {tex}")
        tiered = urban.findall("modExtensions/li/tieredRewards/li")
        if not tiered:
            fail(f"{URBAN_PART} 缺少 tieredRewards")
        has_high = False
        for li in tiered:
            ref = child_text(li, "thingDefName")
            if ref not in mmt_defs:
                fail(f"{URBAN_PART} 奖励引用无效 defName: {ref}")
            if int(li.findtext("maxTier") or "5") >= 4:
                has_high = True
        if not has_high:
            fail(f"{URBAN_PART} 奖励缺少 IV/V 档条目")

    buildings = def_map(parse_xml(BUILDING_XML))
    scanner = buildings.get("MMT_DeepSpaceScanner")
    pool_entries = []
    if scanner is not None:
        for comp in scanner.findall("comps/li"):
            if comp.attrib.get("Class", "").endswith("CompProperties_DeepSpaceScanner"):
                pool_entries = comp.findall("sitePool/li")
    found_pool = False
    for li in pool_entries:
        if (li.findtext("sitePart") or "").strip() == URBAN_PART:
            found_pool = True
            if child_text(li, "factionGuards") != "true":
                fail(f"{URBAN_PART} 扫描池 factionGuards 必须为 true")
            if float(child_text(li, "weight") or "0") <= 0:
                fail(f"{URBAN_PART} 扫描池 weight 必须 > 0")
            if child_text(li, "requiredModPackageId") != AUR_PACKAGE_ID:
                fail(f"{URBAN_PART} 扫描池 requiredModPackageId 应为 {AUR_PACKAGE_ID}")
    if not found_pool:
        fail(f"深空扫描 sitePool 缺少 {URBAN_PART}")

    bp_cs = Path(BP_CS).read_text(encoding="utf-8")
    for token in ("terrainGroups", "roofGroups", "layoutSource", "sourceLayoutName", "UsesExtendedStamp",
                  'Scribe_Values.Look(ref layoutSource', 'Scribe_Collections.Look(ref terrainGroups',
                  'Scribe_Collections.Look(ref roofGroups', 'ref count, "count"', 'ref hitPoints, "hitPoints"',
                  'ref growth, "growth"', 'ref storedEnergy, "storedEnergy"', "ExportFromLayout"):
        if token not in bp_cs:
            fail(f"DungeonBlueprint.cs 缺少扩展成员/持久化：{token}")

    bridge_cs = Path(BRIDGE_CS).read_text(encoding="utf-8")
    if "using AncientMarket_Libraray" in bridge_cs:
        fail("DungeonUrbanRuinsBridge.cs 不得编译期引用 AUR 命名空间")
    for token in ("XMB.AncientUrbanrUins.MO", "MapPortal", "PocketMapExit", "Lootbox",
                  "GetLayouts", "GetEnabledLayouts", "IsAurLootbox", "IsCrossLayerPortalOrElevator"):
        if token not in bridge_cs:
            fail(f"DungeonUrbanRuinsBridge.cs 缺少桥判定/入口：{token}")

    dcs = Path(DUNGEON_CS).read_text(encoding="utf-8")
    for token in ("DungeonBlueprintStore.PickFor(def, tier, map.Size)", "StampUrbanRuinsBlueprint",
                  "IsCrossLayerPortalOrElevator", "IsAurLootbox", "UsesExtendedStamp",
                  "StampBlueprint(map, blueprint, center, faction"):
        if token not in dcs:
            fail(f"Dungeon.cs 缺少城市废墟盖章接线：{token}")

    ecs = Path(EXPLORATION_CS).read_text(encoding="utf-8")
    if "requiredModPackageId" not in ecs or "DungeonUrbanRuinsBridge.IsAurActive" not in ecs:
        fail("Exploration.cs EntryAvailable 未接 requiredModPackageId / IsAurActive 门控")

    scs = Path(SETTINGS_CS).read_text(encoding="utf-8")
    for field in ("urbanRuinsBridgeEnabled", "urbanRuinsReplaceExistingDungeons",
                  "urbanRuinsDisabledLayouts", "dungeonBlueprintMaxEdge"):
        if field not in scs or f'"{field}"' not in scs:
            fail(f"MMTSettings.cs 缺少字段或未持久化：{field}")

    mcs = Path(MOD_CS).read_text(encoding="utf-8")
    for token in ("urbanRuinsBridgeEnabled", "urbanRuinsReplaceExistingDungeons", "ExportFromLayout"):
        if token not in mcs:
            fail(f"MyModeTestMod.cs 设置面板缺少城市废墟 UI 接线：{token}")

    _check_aur_local("AM_BlockedStairs")
    print("urban_ruins_bridge: OK")


SUITES = {"urban_ruins_bridge": validate_urban_ruins_bridge}
