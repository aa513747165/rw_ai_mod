#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Magic Storage 工作台管道直连软兼容静态验证。

桥文件：Source/MyModeTest/Patches/MagicStorageWorkbenchBridge.cs
条件补丁：1.7/Patches/MMT_Patch_MagicStorageWorkbench.xml
"""
from __future__ import annotations

import copy
import glob
import xml.etree.ElementTree as ET
from pathlib import Path

from validate_mod import ROOT, fail, require_files

BRIDGE_CS = "Source/MyModeTest/Patches/MagicStorageWorkbenchBridge.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"
CSPROJ = "Source/MyModeTest/MyModeTest.csproj"
ABOUT_XML = "About/About.xml"
PATCH_XML = "1.7/Patches/MMT_Patch_MagicStorageWorkbench.xml"
PACKAGE_ID = "mjcg.magicstorage"
NODE_CLASS = "MagicStorage.CompProperties_StorageNode"
WORKTABLE_CLASSES = ("Building_WorkTable", "MyModeTest.Building_WeaponEnhanceBench")
AUTO_CLASSES = ("MyModeTest.Building_AutoFarm", "MyModeTest.Building_LivestockMachine")
AUTO_PROCESSOR_COMP = "MyModeTest.CompProperties_AutoProcessor"
CHUNK_DRILL_COMP = "MyModeTest.CompProperties_ChunkDrill"


def _effective_class(td: ET.Element, by_name: dict[str, ET.Element]) -> str:
    seen: set[str] = set()
    cur = td
    while True:
        tc = cur.findtext("thingClass")
        if tc:
            return tc.strip()
        pn = cur.get("ParentName")
        if not pn or pn in seen or pn not in by_name:
            return ""
        seen.add(pn)
        cur = by_name[pn]


def _is_target_xml(td: ET.Element) -> bool:
    """与 MMT_Patch_MagicStorageWorkbench.xml XPath 及 C# IsMmtWorkbench/IsAutoMachineDef 同步。"""
    name = td.findtext("defName") or ""
    tc = (td.findtext("thingClass") or "").strip()
    if not name.startswith("MMT_"):
        return False
    if tc in WORKTABLE_CLASSES or tc in AUTO_CLASSES:
        return True
    comps = td.find("comps")
    if comps is not None:
        for li in comps.findall("li"):
            cls = li.get("Class")
            if cls == AUTO_PROCESSOR_COMP:
                return True
            if cls == CHUNK_DRILL_COMP and (li.findtext("autoDrill") or "").strip() == "true":
                return True
    return False


def _simulate_patch(root: ET.Element) -> None:
    defs = [el for el in root.findall("ThingDef") if (el.findtext("defName") or "").startswith("MMT_")]
    for td in defs:
        if _is_target_xml(td) and td.find("comps") is None:
            comps = ET.SubElement(td, "comps")
            ET.SubElement(comps, "li", {"Class": NODE_CLASS})
    for td in defs:
        comps = td.find("comps")
        if not _is_target_xml(td) or comps is None:
            continue
        has_node = any(li.get("Class") == NODE_CLASS for li in comps.findall("li"))
        if not has_node:
            ET.SubElement(comps, "li", {"Class": NODE_CLASS})


def validate_magic_storage_workbench() -> None:
    require_files([BRIDGE_CS, SETTINGS_CS, MOD_CS, CSPROJ, ABOUT_XML, PATCH_XML])

    about = ET.fromstring((ROOT / ABOUT_XML).read_text(encoding="utf-8"))
    deps = [li.findtext("packageId") for li in about.findall("./modDependencies/li")]
    load_after = [li.text for li in about.findall("./loadAfter/li")]
    if PACKAGE_ID in deps:
        fail("About.xml modDependencies 不应包含 mjcg.magicstorage（软依赖，未安装时 MMT 仍须可运行）")
    if PACKAGE_ID not in load_after:
        fail("About.xml loadAfter 缺少 mjcg.magicstorage 排序提示")

    csproj = (ROOT / CSPROJ).read_text(encoding="utf-8")
    if "MagicStorage" in csproj:
        fail("csproj 不应添加 MagicStorage 编译期引用（软兼容桥须纯反射）")

    bridge = (ROOT / BRIDGE_CS).read_text(encoding="utf-8")
    if "using MagicStorage" in bridge:
        fail("MagicStorageWorkbenchBridge.cs 不得 using MagicStorage（须纯反射）")
    for token in (
        '"MagicStorage.CompStorageNode"',
        '"MagicStorage.MapComponent_StorageNetworks"',
        '"MagicStorage.StorageNetwork"',
        '"MagicStorage.StorageReception"',
        '"MagicStorage.VanillaBillStorage"',
        '"MagicStorage.StorageFuelSupply"',
        '"Deliver"',
        '"CollectIngredients"',
        '"HasOutputOn"',
        '"MapComponentTick"',
        '"EnsureCurrent"',
        "TryPatch(Harmony harmony)",
        "HasOutputOnPostfix",
        "CollectIngredientsPrefix",
        "MapTickPostfix",
        "CollectOutputsForBench",
        "IsMmtAutoMachine",
        "SupplyAutoMachineFuel",
        "CollectOutputsForAutoMachine",
        "IsExternalBridgeBench",
        "InjectExternalBenchNodes",
        "RunExternalBenchNodeInjection",
        "StaticConstructorOnStartup",
        "CompProperties_StorageNode",
        "IsReservedByAnyoneOf",
        "ForbidUtility.IsForbidden",
        "ReferenceEquals",
        "Log.ErrorOnce",
    ):
        if token not in bridge:
            fail(f"MagicStorageWorkbenchBridge.cs 缺少关键接缝 {token}")

    mod_cs = (ROOT / MOD_CS).read_text(encoding="utf-8")
    if "MagicStorageWorkbenchBridge.TryPatch(harmony);" not in mod_cs:
        fail("MyModeTestMod.cs 构造函数未调用 MagicStorageWorkbenchBridge.TryPatch(harmony)")

    settings_cs = (ROOT / SETTINGS_CS).read_text(encoding="utf-8")
    if "magicStorageBridgeEnabled" not in settings_cs:
        fail("MMTSettings.cs 缺少 magicStorageBridgeEnabled 总开关字段")
    if bridge.count("MMTSettings.MagicStorageBridgeEnabled") < 4:
        fail("MagicStorageWorkbenchBridge.cs 未在 MMT 工作台/自动化设备/非 MMT 工作台/节点注入处统一接总开关")

    patch = ET.parse(ROOT / PATCH_XML).getroot()
    ops = patch.findall("Operation")
    if len(ops) != 2 or any(op.get("Class") != "PatchOperationAdd" for op in ops):
        fail("MagicStorage 工作台补丁应为两个 PatchOperationAdd（无 comps 先建节点容器，再补已有 comps）")
    for op in ops:
        if op.get("MayRequire") != PACKAGE_ID:
            fail("MagicStorage 工作台补丁 Operation 必须带 MayRequire='mjcg.magicstorage'")
        xpath = op.findtext("xpath") or ""
        for needle in (
            "MMT_", "Building_WorkTable", "MyModeTest.Building_WeaponEnhanceBench",
            "MyModeTest.Building_AutoFarm", "MyModeTest.Building_LivestockMachine",
            AUTO_PROCESSOR_COMP, CHUNK_DRILL_COMP, "autoDrill = 'true'",
        ):
            if needle not in xpath:
                fail(f"补丁 xpath 缺少目标限定 {needle}: {xpath}")
        value = op.find("value")
        classes = [] if value is None else [li.get("Class") for li in value.iter("li")]
        if classes != [NODE_CLASS]:
            fail(f"补丁 value 必须只追加一个 {NODE_CLASS}，实际 {classes}")

    by_name: dict[str, ET.Element] = {}
    concrete: list[ET.Element] = []
    for path in glob.glob(str(ROOT / "1.7/Defs/**/*.xml"), recursive=True):
        tree = ET.parse(path).getroot()
        for td in tree.findall("ThingDef"):
            key = td.get("Name") or td.findtext("defName")
            if key:
                by_name[key] = td
            if td.findtext("defName"):
                concrete.append(td)

    worktables = [
        td for td in concrete
        if (td.findtext("defName") or "").startswith("MMT_")
        and _effective_class(td, by_name) in WORKTABLE_CLASSES
    ]
    if len(worktables) < 40:
        fail(f"MMT 工作台数量异常偏少：{len(worktables)}")
    for td in worktables:
        name = td.findtext("defName")
        if (td.findtext("thingClass") or "").strip() not in WORKTABLE_CLASSES:
            fail(f"{name} 未显式写出 thingClass，补丁 XPath 无法直接匹配")
    work_names = {td.findtext("defName") for td in worktables}
    for expected in ("MMT_HandFurnace", "MMT_MedicalTable", "MMT_WeaponEnhanceBench"):
        if expected not in work_names:
            fail(f"工作台目标集合缺少 {expected}")

    auto_names = {
        td.findtext("defName") for td in concrete
        if _is_target_xml(td) and (td.findtext("thingClass") or "").strip() not in WORKTABLE_CLASSES
    }
    expected_auto = {
        "MMT_AutoGrinder", "MMT_AutoSieve", "MMT_CrystalIncubator",
        "MMT_AutoChunkDrill", "MMT_AutoFarm", "MMT_LivestockMachine",
    }
    if auto_names != expected_auto:
        fail(f"自动化设备目标集合不符：期望 {sorted(expected_auto)}，实际 {sorted(auto_names)}")
    for name in ("MMT_ChunkDrill", "MMT_ElectricChunkDrill", "MMT_Hopper"):
        if name in auto_names or name in work_names:
            fail(f"{name} 非自动化直连目标，不应被注入 CompStorageNode")

    # XPath 直接按 thingClass/comps 子节点匹配，目标 ThingDef 必须显式声明对应节点
    for td in concrete:
        if _is_target_xml(td):
            name = td.findtext("defName")
            tc = (td.findtext("thingClass") or "").strip()
            if not tc:
                fail(f"{name} 未显式写出 thingClass，补丁 XPath 无法直接匹配")

    target_names = work_names | auto_names
    sim_root = ET.Element("Defs")
    for td in concrete:
        sim_root.append(copy.deepcopy(td))
    _simulate_patch(sim_root)
    for sim_td in sim_root.findall("ThingDef"):
        name = sim_td.findtext("defName") or ""
        comps = sim_td.find("comps")
        node_count = 0 if comps is None else sum(
            1 for li in comps.findall("li") if li.get("Class") == NODE_CLASS
        )
        expected = 1 if name in target_names else 0
        if node_count != expected:
            fail(f"{name} 模拟补丁后 {NODE_CLASS} 数量为 {node_count}，期望 {expected}")


SUITES = {"magic_storage_workbench": validate_magic_storage_workbench}
