#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""公会委托板联动（GUILD FACTION ADD-ON 软依赖注入）静态验证。

桥文件：Source/MyModeTest/Quests/GuildBoardQuestBridge.cs
设计文档：docs/mmt-guildboard-integration.md
"""
from __future__ import annotations

import xml.etree.ElementTree as ET
from pathlib import Path

from validate_mod import ROOT, fail, require_files

BRIDGE_CS = "Source/MyModeTest/Quests/GuildBoardQuestBridge.cs"
GUILD_QUEST_CS = "Source/MyModeTest/Quests/GuildQuest.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"
CSPROJ = "Source/MyModeTest/MyModeTest.csproj"
ABOUT_XML = "About/About.xml"


def _text(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def validate_guildboard() -> None:
    require_files([BRIDGE_CS, GUILD_QUEST_CS, SETTINGS_CS, MOD_CS, CSPROJ, ABOUT_XML])

    bridge = _text(BRIDGE_CS)
    csproj = _text(CSPROJ)
    about_text = _text(ABOUT_XML)
    about = ET.fromstring(about_text)

    # 软依赖纪律：不编译期引用 GuildFactionAddon.dll、不进硬依赖
    if "GuildFactionAddon.dll" in csproj or "GuildFactionAddon" in csproj:
        fail("csproj 不应添加 GuildFactionAddon 编译期引用（软依赖桥须纯反射）")
    if "using GuildFactionAddon" in bridge:
        fail("GuildBoardQuestBridge.cs 不得 using GuildFactionAddon（须纯反射软依赖）")
    deps = [li.text for li in about.findall("./modDependencies/li/packageId")]
    if "Poupun.GuildFactionAddon" in deps:
        fail("About.xml modDependencies 不应包含 Poupun.GuildFactionAddon（软依赖）")
    load_after = [li.text for li in about.findall("./loadAfter/li")]
    if "Poupun.GuildFactionAddon" not in load_after:
        fail("About.xml loadAfter 缺少 Poupun.GuildFactionAddon 排序提示")

    # 桥接目标类型与方法
    for token in (
        '"GuildFactionAddon.GuildQuestBoardWorldComponent"',
        '"GuildFactionAddon.GuildQuestBoardEntry"',
        '"GuildFactionAddon.Dialog_GuildQuestBoard"',
        '"RollDailyEntries"',
        '"AcceptEntry"',
        '"RemoveEntry"',
        '"QuestKindLabel"',
        '"ShortDescription"',
        "RollDailyEntriesPostfix",
        "KindLabelPostfix",
        "ShortDescPostfix",
        "AcceptPrefix",
        "PauseAutoOffer",
        "GrantBoardGoodwill",
        "MmtGuildBoardRecord",
    ):
        if token not in bridge:
            fail(f"GuildBoardQuestBridge.cs 缺少关键接缝 {token}")

    # GuildQuest.cs：任务生成复用入口、预掷目标、好感、完成检测与暂停独立发单
    gq = _text(GUILD_QUEST_CS)
    for token in (
        "boardRecords",
        'Scribe_Collections.Look(ref boardRecords, "guildBoardMmtRecords", LookMode.Deep)',
        "presetKindDefName",
        "fromGuildBoard",
        "public bool CreateMmtHunt(",
        "GuildBoardQuestBridge.PauseAutoOffer",
        "GuildBoardQuestBridge.GrantBoardGoodwill(rank)",
    ):
        if token not in gq:
            fail(f"GuildQuest.cs 缺少联动改造 {token}")

    # 完成检测循环必须在 TalentQuestsEnabled 早退之前（保证关闭总开关后已接委托照常结算）
    tick_start = gq.find("public override void GameComponentTick()")
    if tick_start < 0:
        fail("GuildQuest.cs 缺少 GameComponentTick")
    tick_body = gq[tick_start:tick_start + 2600]
    idx_check = tick_body.find("hunt.CheckCompletion();")
    idx_gate = tick_body.find("if (!MMTSettings.TalentQuestsEnabled)")
    if idx_check < 0 or idx_gate < 0 or idx_check > idx_gate:
        fail("GameComponentTick 中 hunt.CheckCompletion 必须位于 TalentQuestsEnabled 早退判断之前")

    # 设置项三处同步（字段、重置默认、ExposeData）与 UI / TryPatch 接线
    st = _text(SETTINGS_CS)
    for token in (
        "guildBoardIntegrationEnabled",
        "guildBoardMmtCount",
        "GuildBoardIntegrationEnabled",
        "GuildBoardMmtCount",
        'Scribe_Values.Look(ref guildBoardIntegrationEnabled, "guildBoardIntegrationEnabled", true)',
        'Scribe_Values.Look(ref guildBoardMmtCount, "guildBoardMmtCount", 3)',
    ):
        if token not in st:
            fail(f"MMTSettings.cs 缺少设置同步 {token}")
    mc = _text(MOD_CS)
    if "GuildBoardQuestBridge.TryPatch(harmony);" not in mc:
        fail("MyModeTestMod.cs 构造函数未调用 GuildBoardQuestBridge.TryPatch(harmony)")
    if "s.guildBoardIntegrationEnabled" not in mc or "s.guildBoardMmtCount" not in mc:
        fail("MyModeTestMod.cs 设置窗口缺少公会板联动复选框/条数滑条")


SUITES = {"guildboard": validate_guildboard}
