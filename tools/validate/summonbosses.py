#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""召唤兽 Boss 移植（RimWorld: Summons，已获授权）静态验证（由 tools/validate_new.py 自动发现）。

校验点（逐只 Boss）：
- 种族/PawnKindDef/技能/ThinkTree 四件套齐全，关键字段符合设计（纯 CD 技能、
  fleshType Insectoid 派系路由、combatPower 与原作一致、abilities 列表与 ThinkTree 节点互相对应）；
- 三向贴图（_south/_east/_north）与发光叠层、技能图标、音效文件存在；
- Boss 召唤器白名单已登记。
"""
from __future__ import annotations

import os
import re

from validate_mod import (
    assert_equal,
    child_text,
    def_map,
    fail,
    li_values,
    parse_xml,
    require_files,
)

SUMMONER_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Dungeon.xml"
SOUNDS_XML = "1.7/Defs/SoundDefs/MMT_Sounds_SummonBoss.xml"
PROJ_XML = "1.7/Defs/ThingDefs_Misc/MMT_Projectiles_SummonBoss.xml"
DELAYED_STRIKE_XML = "1.7/Defs/ThingDefs_Misc/MMT_DelayedStrike.xml"
HEDIFFS_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_SummonBoss.xml"
CS_DIR = "Source/MyModeTest/SummonBoss"
TEX_ROOT = "1.7/Textures/Things/Pawn/Summons"
SND_ROOT = "1.7/Sounds/Summons"

# 每只 Boss 一档：defName 前缀/种族/PawnKind/技能/贴图目录/发光目录/音效目录/combatPower。
# 按移植批次逐只追加。
BOSSES = [
    {
        "name": "Varkhan",
        "race": "MMT_SummonVarkhan",
        "kind": "MMT_BossVarkhan",
        "abilities": ("MMT_BossVarkhan_EmberRock", "MMT_BossVarkhan_Doomstar"),
        "combat_power": "500",
        "move_speed": "4.6",
        "tex_dirs": ("Varkhan", "VarkhanAura", "VarkhanGlow"),
        "sound_dir": "Varkhan",
        "sounds": ("MMT_SummonVarkhan_Entrance", "MMT_SummonVarkhan_Ecstasy"),
        "icons": ("Varkhan_Special", "Varkhan_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonVarkhan.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonVarkhan.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonVarkhan.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonVarkhan.xml",
    },
    {
        "name": "Isharu",
        "race": "MMT_SummonIsharu",
        "kind": "MMT_BossIsharu",
        "abilities": ("MMT_BossIsharu_GuardianRay", "MMT_BossIsharu_Judgment"),
        # 授予 PawnKind 但不进 ThinkTree 的技能（友方技能 AI 无法瞄准，Boss 侧走种族 comp 自动施放）
        "extra_abilities": ("MMT_BossIsharu_HealingLight",),
        "combat_power": "400",
        "move_speed": "7.2",
        "tex_dirs": ("Isharu", "IsharuAura", "IsharuGlow"),
        "sound_dir": "Isharu",
        "sounds": ("MMT_SummonIsharu_Entrance", "MMT_SummonIsharu_Ecstasy"),
        "icons": ("Isharu_Special", "Isharu_Ecstasy", "Isharu_Nature"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonIsharu.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonIsharu.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonIsharu.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonIsharu.xml",
    },
    {
        "name": "Saryth",
        "race": "MMT_SummonSaryth",
        "kind": "MMT_BossSaryth",
        "abilities": ("MMT_BossSaryth_LightningZap", "MMT_BossSaryth_BallLightning",
                      "MMT_BossSaryth_Thunderstorm"),
        "combat_power": "260",
        "move_speed": "2.8",
        "tex_dirs": ("Saryth", "SarythGlow"),
        "sound_dir": "Saryth",
        # 雷暴演出音原作即复用 Isharu/Ecstasy 的 ogg；MMT_SummonZap 走原版文件夹 grain 不校验 ogg
        "sounds": ("MMT_SummonSaryth_Entrance", "MMT_SummonSaryth_Ecstasy"),
        "icons": ("Saryth_Basic", "Saryth_Special", "Saryth_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonSaryth.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonSaryth.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonSaryth.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonSaryth.xml",
    },
    {
        "name": "Seylune",
        "race": "MMT_SummonSeylune",
        "kind": "MMT_BossSeylune",
        "abilities": ("MMT_BossSisters_FrostBind", "MMT_BossSisters_PolarNight"),
        "combat_power": "220",
        "move_speed": "6.2",
        "tex_dirs": ("Seylune",),
        "sound_dir": "Sisters",
        "sounds": ("MMT_SummonSisters_Entrance", "MMT_SummonSisters_Ecstasy",
                   "MMT_SummonIceHit", "MMT_SummonIceShatter"),
        "icons": ("Seylune_FrostBind", "Sisters_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonSisters.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonSisters.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonSisters.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonSisters.xml",
    },
    {
        "name": "Vaelith",
        "race": "MMT_SummonVaelith",
        "kind": "MMT_BossVaelith",
        "abilities": ("MMT_BossSisters_GlacierFall", "MMT_BossSisters_IceNova",
                      "MMT_BossSisters_PolarNight"),
        "combat_power": "300",
        "move_speed": "5.4",
        "tex_dirs": ("Vaelith",),
        "sound_dir": "Sisters",
        "sounds": ("MMT_SummonIceCrash", "MMT_SummonWinterChime"),
        "icons": ("Vaelith_GlacierFall", "Sisters_Nature", "Sisters_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonSisters.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonSisters.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonSisters.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonSisters.xml",
    },
    {
        "name": "Eiravel",
        "race": "MMT_SummonEiravel",
        "kind": "MMT_BossEiravel",
        # 治疗型 Boss：技能不进 ThinkTree（种族 comp 自动施放），全部走 extra_abilities
        "abilities": (),
        "extra_abilities": ("MMT_BossEiravel_Mending", "MMT_BossEiravel_VerdantPulse",
                            "MMT_BossEiravel_ElderTree"),
        "combat_power": "250",
        "move_speed": "6.8",
        "tex_dirs": ("Eiravel", "EiravelGlow"),
        "sound_dir": "Eiravel",
        "sounds": ("MMT_SummonEiravel_Entrance", "MMT_SummonEiravel_Ecstasy"),
        "icons": ("Eiravel_Basic", "Eiravel_Special", "Eiravel_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonEiravel.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonEiravel.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonEiravel.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonEiravel.xml",
    },
    {
        "name": "Ordrahm",
        "race": "MMT_SummonOrdrahm",
        "kind": "MMT_BossOrdrahm",
        "abilities": ("MMT_BossOrdrahm_BladeStorm",),
        # 友方技能（武器祝福/钢甲新星）授予 PawnKind 但不进树，Boss 侧走 CompMMTForgeKeeper
        "extra_abilities": ("MMT_BossOrdrahm_ForgeBlessing", "MMT_BossOrdrahm_AnvilWard"),
        "combat_power": "380",
        "move_speed": "4.2",
        "tex_dirs": ("Ordrahm", "OrdrahmGlow"),
        "sound_dir": "Ordrahm",
        # 刃风暴演出音原作 clipPath 即指向 Isharu/Ecstasy（保留原作听感）
        "sounds": ("MMT_SummonOrdrahm_Entrance", "MMT_SummonOrdrahm_Ecstasy"),
        "icons": ("Ordrahm_Basic", "Ordrahm_Special", "Ordrahm_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonOrdrahm.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonOrdrahm.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonOrdrahm.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonOrdrahm.xml",
    },
    {
        "name": "Aeloth",
        "race": "MMT_SummonAeloth",
        "kind": "MMT_BossAeloth",
        "abilities": ("MMT_BossAeloth_WindBlade", "MMT_BossAeloth_StormStream",
                      "MMT_BossAeloth_Tempest"),
        "combat_power": "360",
        "move_speed": "5.2",
        "tex_dirs": ("Aeloth",),
        "sound_dir": "Aeloth",
        # 风暴演出音原作 clipPath 即指向 Isharu/Ecstasy（保留原作听感）
        "sounds": ("MMT_SummonAeloth_Entrance", "MMT_SummonAeloth_Ecstasy",
                   "MMT_SummonAeloth_BladeCast", "MMT_SummonAeloth_BladeHit",
                   "MMT_SummonAeloth_SpinUp", "MMT_SummonAeloth_Blast",
                   "MMT_SummonAeloth_Howl"),
        "icons": ("Aeloth_Basic", "Aeloth_Special", "Aeloth_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonAeloth.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonAeloth.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonAeloth.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonAeloth.xml",
    },
    {
        "name": "Kaethros",
        "race": "MMT_SummonKaethros",
        "kind": "MMT_BossKaethros",
        "abilities": ("MMT_BossKaethros_WaterPrison", "MMT_BossKaethros_Tsunami"),
        "combat_power": "320",
        "move_speed": "6.6",
        "tex_dirs": ("Kaethros", "KaethrosGlow"),
        "sound_dir": "Kaethros",
        # 海啸演出音原作 clipPath 即指向 Isharu/Ecstasy（保留原作听感）
        "sounds": ("MMT_SummonKaethros_Entrance", "MMT_SummonKaethros_Ecstasy"),
        "icons": ("Kaethros_Basic", "Kaethros_Special", "Kaethros_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonKaethros.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonKaethros.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonKaethros.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonKaethros.xml",
    },
    {
        "name": "Raizan",
        "race": "MMT_SummonRaizan",
        "kind": "MMT_BossRaizan",
        "abilities": ("MMT_BossRaizan_Onslaught", "MMT_BossRaizan_BladeWhirl"),
        "combat_power": "380",
        "move_speed": "4.4",
        "tex_dirs": ("Raizan",),
        "sound_dir": "Raizan",
        # 刃旋斩演出音原作 clipPath 即指向 Isharu/Ecstasy（保留原作听感）
        "sounds": ("MMT_SummonRaizan_Entrance", "MMT_SummonRaizan_Ecstasy",
                   "MMT_SummonRaizan_Dash", "MMT_SummonRaizan_Cut",
                   "MMT_SummonRaizan_Sheathe"),
        "icons": ("Raizan_Special", "Raizan_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonRaizan.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonRaizan.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonRaizan.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonRaizan.xml",
    },
    {
        "name": "Azrakh",
        "race": "MMT_SummonAzrakh",
        "kind": "MMT_BossAzrakh",
        "abilities": ("MMT_BossAzrakh_Gaze", "MMT_BossAzrakh_AbyssHold",
                      "MMT_BossAzrakh_Worldbreak"),
        "combat_power": "420",
        "move_speed": "1",
        "tex_dirs": ("Azrakh", "AzrakhGlow"),
        "sound_dir": "Azrakh",
        # 灭世演出音原作 clipPath 即指向 Isharu/Ecstasy（保留原作听感）
        "sounds": ("MMT_SummonAzrakh_Entrance", "MMT_SummonAzrakh_Ecstasy",
                   "MMT_SummonAzrakh_Charge", "MMT_SummonAzrakh_Beam",
                   "MMT_SummonAzrakh_Chain", "MMT_SummonAzrakh_Crack",
                   "MMT_SummonAzrakh_Roar", "MMT_SummonAzrakh_Swallow",
                   "MMT_SummonAzrakh_Dread"),
        "icons": ("Azrakh_Basic", "Azrakh_Special", "Azrakh_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonAzrakh.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonAzrakh.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonAzrakh.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonAzrakh.xml",
    },
]


def _check_boss(b: dict) -> None:
    name = b["name"]
    require_files([b["race_xml"], b["kind_xml"], b["tree_xml"], b["ability_xml"]])

    # ---- 种族 ----
    races = def_map(parse_xml(b["race_xml"]))
    if b["race"] not in races:
        fail(f"{name} 种族 ThingDef 缺少 {b['race']}")
    race = races[b["race"]]
    race_node = race.find("race")
    stats = race.find("statBases")
    if race_node is None or stats is None:
        fail(f"{name} 种族缺少 race/statBases")
    assert_equal(child_text(stats, "MoveSpeed"), b["move_speed"], f"{name} 移速（原作数值）")
    assert_equal(child_text(race_node, "fleshType"), "Insectoid",
                 f"{name} fleshType（仅伤害风味；派系路由走 PawnKindDef modExtension）")
    assert_equal(child_text(race_node, "thinkTreeMain"), "MMT_Summon" + name, f"{name} 主 ThinkTree")
    assert_equal(child_text(race_node, "thinkTreeConstant"), "MMT_SummonBossConstant", f"{name} constant ThinkTree")
    if race_node.findtext("bloodDef") is not None and race_node.find("bloodDef").get("IsNull") != "True":
        fail(f"{name} 应无血液（召唤兽不流血）")

    # ---- PawnKind ----
    kinds = def_map(parse_xml(b["kind_xml"]))
    if b["kind"] not in kinds:
        fail(f"{name} PawnKindDef 缺少 {b['kind']}")
    kind = kinds[b["kind"]]
    assert_equal(child_text(kind, "race"), b["race"], f"{name} PawnKind race")
    assert_equal(child_text(kind, "combatPower"), b["combat_power"], f"{name} combatPower（与原作一致）")
    abs_ = [li.text for li in kind.findall("abilities/li")]
    for a in b["abilities"] + b.get("extra_abilities", ()):
        if a not in abs_:
            fail(f"{name} PawnKind abilities 缺少 {a}")
    exts = kind.findall("modExtensions/li")
    if not any(e.get("Class") == "MyModeTest.DefModExtension_MMTMonsterFaction" for e in exts):
        fail(f"{name} PawnKind 缺少 DefModExtension_MMTMonsterFaction（魔物派系路由）")

    # ---- ThinkTree：每个技能各挂一个 JobGiver_AIAbilityFight ----
    tree_text = open(b["tree_xml"], encoding="utf-8").read()
    for a in b["abilities"]:
        if f"<ability>{a}</ability>" not in tree_text:
            fail(f"{name} ThinkTree 缺少技能节点 {a}")

    # ---- 技能：树内技能必须纯 CD + aiCanUse；树外技能只需存在 + 有 comp ----
    abilities = def_map(parse_xml(b["ability_xml"]))
    for a in b["abilities"] + b.get("extra_abilities", ()):
        if a not in abilities:
            fail(f"{name} AbilityDef 缺少 {a}")
        ab = abilities[a]
        if ab.find("cooldownTicksRange") is None:
            fail(f"{a} 必须为纯 CD 路线（cooldownTicksRange）")
        if ab.find("comps/li") is None:
            fail(f"{a} 缺少效果桶 comp")
        if a in b["abilities"]:
            if child_text(ab, "aiCanUse") != "true" or child_text(ab, "ai_IsOffensive") != "true":
                fail(f"{a} 必须 aiCanUse + ai_IsOffensive（JobGiver_AIAbilityFight 驱动）")

    # ---- 贴图：本体/光环/发光三向 ----
    for d in b["tex_dirs"]:
        for suffix in ("_south", "_east", "_north"):
            path = f"{TEX_ROOT}/{d}/{d}{suffix}.png"
            if not os.path.isfile(path):
                fail(f"{name} 贴图缺失 {path}")

    # ---- 技能图标 ----
    for icon in b["icons"]:
        path = f"{TEX_ROOT}/Abilities/{icon}.png"
        if not os.path.isfile(path):
            fail(f"{name} 技能图标缺失 {path}")

    # ---- 音效：SoundDef + ogg 文件 ----
    sounds = def_map(parse_xml(SOUNDS_XML))
    for s in b["sounds"]:
        if s not in sounds:
            fail(f"{name} SoundDef 缺少 {s}")
        clip = sounds[s].find(".//clipPath")
        if clip is None or not clip.text:
            fail(f"{s} 缺少 clipPath")
        ogg = f"1.7/Sounds/{clip.text}.ogg"
        if not os.path.isfile(ogg):
            fail(f"{s} 音频文件缺失 {ogg}")

    # ---- Boss 召唤器白名单 ----
    summoner_text = open(SUMMONER_XML, encoding="utf-8").read()
    if f"<li>{b['kind']}</li>" not in summoner_text:
        fail(f"{name} 未登记进 Boss 召唤器白名单（{SUMMONER_XML}）")


def validate_summonbosses() -> None:
    require_files([SUMMONER_XML, SOUNDS_XML, PROJ_XML, DELAYED_STRIKE_XML])
    for cs in ("BossEntrance.cs", "EmberRock.cs", "SummonBossDebugActions.cs"):
        if not os.path.isfile(os.path.join(CS_DIR, cs)):
            fail(f"召唤兽 Boss C# 文件缺失 {CS_DIR}/{cs}")
    # 二段喷发计时器（末日星类技能依赖）
    delayed = def_map(parse_xml(DELAYED_STRIKE_XML))
    if "MMT_EruptionTimer" not in delayed:
        fail("MMT_DelayedStrike.xml 缺少 MMT_EruptionTimer（二段喷发计时器）")
    # 共享 constant 树（定义在 Varkhan 的树文件，全召唤兽 Boss 共用）
    shared_tree = open("1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonVarkhan.xml", encoding="utf-8").read()
    if "MMT_SummonBossConstant" not in shared_tree:
        fail("共享 constant 树 MMT_SummonBossConstant 未定义")
    # 状态 hediff：带 comps 的 HediffDef 必须显式 HediffWithComps（缺省 Hediff 会报 config error）
    require_files([HEDIFFS_XML])
    for h in parse_xml(HEDIFFS_XML).findall("HediffDef"):
        name = h.findtext("defName")
        if h.find("comps/li") is not None and h.findtext("hediffClass") != "Verse.HediffWithComps":
            fail(f"{name} 带 comps 但 hediffClass 不是 Verse.HediffWithComps")
    # 自身施放大招（Worldbreak/BladeWhirl）：JobGiver_AIAbilityFight 要求选中敌方 pawn，
    # canTargetPawns=false 的技能必须 targetRequired=false + JobGiver_AICastAbilityOnSelf（原版 FireBurst 范式）
    for boss in BOSSES:
        tree_text = open(boss["tree_xml"], encoding="utf-8").read()
        ability_text = open(boss["ability_xml"], encoding="utf-8").read()
        for m in re.finditer(r'<li Class="JobGiver_AICastAbilityOnSelf">\s*<ability>([A-Za-z_]+)</ability>', tree_text):
            ab = m.group(1)
            block = re.search(r'<AbilityDef>\s*<defName>' + ab + r'</defName>.*?</AbilityDef>', ability_text, re.S)
            if block is None:
                fail(f"{boss['name']} ThinkTree 引用的自施放技能 {ab} 在 AbilityDef 中不存在")
            elif "<targetRequired>false</targetRequired>" not in block.group(0):
                fail(f"{ab} 走 JobGiver_AICastAbilityOnSelf 但缺 <targetRequired>false</targetRequired>")
    # EmberRock 弹体必须高抛（否则被墙拦截，与迫击炮式设计不符）
    proj_text = open(PROJ_XML, encoding="utf-8").read()
    ember = re.search(r'<ThingDef[^>]*>\s*<defName>MMT_ProjEmberRock</defName>.*?</ThingDef>', proj_text, re.S)
    if ember is None or "<flyOverhead>true</flyOverhead>" not in ember.group(0):
        fail("MMT_ProjEmberRock 缺少 <flyOverhead>true</flyOverhead>（迫击炮式高抛）")
    # 攻击性 AoE comp 的 targetFriendly 必须显式 false（基类默认 true 会把预览圈画成友方绿色）
    import os.path as _osp
    for cs in os.listdir(CS_DIR):
        if not cs.endswith(".cs"):
            continue
        text = open(_osp.join(CS_DIR, cs), encoding="utf-8").read()
        for m in re.finditer(r'class (CompProperties_MMT\w+) : CompProperties_MMTAoETargetBase\s*\{', text):
            cls = m.group(1)
            # 从类声明到构造函数结束块内找 targetFriendly
            seg = text[m.start():m.start() + 3000]
            ctor = re.search(cls.split("_", 1)[0] and cls + r"\(\)\s*\{(.*?)\n        \}", seg, re.S)
            body = ctor.group(1) if ctor else ""
            if "targetFriendly" not in body:
                fail(f"{cls} 未在构造函数显式设置 targetFriendly（基类默认 true，攻击性技能预览圈会画成友方绿色）")
    for b in BOSSES:
        _check_boss(b)


SUITES = {"summonbosses": validate_summonbosses}
