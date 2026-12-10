# MMT 召唤兽 Boss 移植（RimWorld: Summons）

> 手工维护的设计/进度文档。源 mod：`D:\steamcmd\steamapps\workshop\content\294100\3843714467`
> （RimWorld: Summons，Shuruna，**已获授权**：贴图/音效/技能设计移植）。
> 反编译数值参照：`docs/temp/summons_rev/skill_constants.md`（临时产物，勿在正式文档引用）。

## 移植范围

- **要**：10 只召唤兽的 Boss 化（种族+PawnKind+方向贴图+发光叠层+专属音效）与战斗技能
  （Basic=近战工具/远程 verb，Special/Ecstasy=AbilityDef），逐只对照反编译数值。
- **不要**：水晶收集/绑定仪式/strain/Ecstasy 充能/图鉴/Nature 基地效用/佣兵报价信任系统。
  战斗相关被动保留（Azrakh 恐惧光环、Ordrahm 反伤、Sisters 碎冰连携、Kaethros 浸湿）。
- **投放**：仅 Dev Boss 召唤器（白名单 `MMT_Buildings_Dungeon.xml`），不进 BossPool/副本轮换。
- **简化**：登场=生成演出 comp（音效+震屏+尘爆，`CompMMTBossEntrance`），不做原作全套登场动画。

## 通用模式（对照火元素领主）

- 种族：`BasePawn` 父类，fleshType Insectoid（仅伤害风味）、alwaysViolent、无血液、
  `thinkTreeConstant=MMT_SummonBossConstant`、glower comp + 登场 comp。
- 派系：PawnKindDef 挂 `DefModExtension_MMTMonsterFaction` → 魔物派系，不经 ManhunterPermanent。
- 渲染树：复刻原作 PawnRenderTreeDef 结构（Aura 底层光环 + Body(`PawnRenderNodeWorker_AnimalBody`)
  + Glow 发光叠层（MoteGlow）+ Wounds），原作自定义 Pulse/Stride worker 省略=静态光环。
  **渲染树 defName 须与种族错开**（如 `MMT_SummonVarkhanTree`），否则校验 def_map 撞名。
- 技能：纯 CD（cooldownTicksRange），aiCanUse+ai_IsOffensive，JobGiver_AIAbilityFight 驱动；
  ThinkTree 节点顺序=施放优先级（短 CD 在前，大招在其后利用冷却间隙施放）。
  Ecstasy 级大招以长 CD（~15000 tick）替代原作的充能+修养机制。
- C# 集中在 `Source/MyModeTest/SummonBoss/`；视觉参数全走 XML（AGENTS.md 约定）。
- 校验：`tools/validate/summonbosses.py`（`validate_new.py summonbosses`），每批逐只追加 BOSSES 表。

## 批次进度

### ✅ 批次 0 · 基建（2026-12-10）

- 反编译提取全部技能数值（`docs/temp/summons_rev/`）。
- 资产：贴图 153 张（本体/光环/发光/Fx/Grove/Water/Light/图标）→ `1.7/Textures/Things/Pawn/Summons/`；
  音效 35 条 → `1.7/Sounds/Summons/`。
- C#：`SummonBoss/BossEntrance.cs`（登场演出 comp）、`SummonBoss/EmberRock.cs`（燃烧巨石投射物）；
  `SkillDelayedStrike` 桶扩展**二段喷发**（eruption* 参数 + `Thing_MMTEruption` + Def `MMT_EruptionTimer`）。

### ✅ 批次 1 · Varkhan 灰烬之王（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 重拳 | 种族近战工具 ×2 | Blunt 38 / 2.0s / AP 0.5 |
| Special 燃烧巨石 | `MMT_ProjEmberRock` 投射物（`Projectile_MMTEmberRock`） | Bomb 35/r2.9/AP0.5 + 二段 Flame 8/r2.175/引燃0.7 + 残留石块 + 震屏；CD 15s，射程 26 |
| Ecstasy 末日星 | `CompProperties_MMTDelayedStrike` + 二段喷发 | 撞击 Flame 90/r11.5/AP1.0，+2.8s 喷发 Flame 50/r6.5/引燃0.8；敌我不分；Boss 化 CD 250s，射程 45 |

- 未移植：近战火焰打击感（BlowExtension flames，依附于通用近战 hook，随冬之姐妹批次一起做）；
  热力光环/火化（Nature，外围机制）。

## 后续批次技能备忘（数值见反编译参照）

- **Isharu**（光，500）：守护射线=扇形光束 34/AP0.6/深24格 20°；天国审判=跃天+符咒圈+光印穿甲 75/r12。
- **Saryth**（雷）：雷杖普攻 Burn 30/AP0.5 必中（ Verb_Lightning，浸湿加成）；球状闪电=自身新星 26/AP0.5/r12+EMP 8s；雷暴=每敌落雷 45+爆裂 45/AP0.8+EMP 12s。
- **冬之姐妹**（双子）：冰封 720tick（碎冰 40/AP0.6）、冰川坠落 26/r4.5+眩晕90tick、极夜=冰封30+碎裂60/r10。
- **Eiravel**：治疗流 25/单体、翠绿脉冲 5 波×10/r8、远古树 20+35+全愈/r15。
- **Ordrahm**：武器祝福（近战×1.5/远程CD×0.7 40s）、钢甲新星（+40%利/+30%钝热 60s/r9）、刃风暴双波 26×36刃/r12+眩晕210tick；反伤 6+35%。
- **Aeloth**：风刃 24/射程26、风暴气流=锥形击退6格 16伤/22格 26°半角、风暴=4龙卷卷起抛落 30/r11；飞行。
- **Kaethros**：潮汐斩+浸湿（25s：不可燃/雷伤×1.5/冰控×1.5）、水牢=吸入+禁锢+6×6溺伤+爆裂14/r8、海啸=推进波 55+拍落35/AP0.6/14格。
- **Raizan**：巨剑溅射（cleave）、猛袭=冲锋+5×14斩+终结40击退/射程13、一刀（简化去报价）。
- **Azrakh**：站桩（DefModExtension_MMTImmobile）、深渊凝视 42/AP0.6+溅射18/r2.4/射程45、锁链束缚20s+拖曳（r4.5）、灭世赌博（50%+10%/被缚≤90%，湮灭 r12 vs 全图光束宽2.5）、恐惧光环（600tick 波/近处逃跑）。

## 手动测试清单

1. Dev 模式放 Boss 召唤器 → 选「灰烬之王」→ 敌对生成：登场音+震屏+尘爆、发光叠层/光环渲染正常。
2. 观察 AI 施放：开场燃烧巨石（15s CD 循环）→ 巨石冷却间隙放末日星（预警圈→陨石→火柱喷发）。
3. 核对：巨石落地留石块、引燃地面；末日星敌我不分（波及 Boss 己方）；BossHud 血条正常。
4. 读档/再生成无红字（登场 comp 读档不重播）。
5. 玩家侧技能实测：Dev 调试菜单「MMT 召唤兽 → 授予全部召唤兽技能（选中小人）」，
   选中殖民者一键获得全部已移植技能（手动瞄准施放，验证 AoE 预览/伤害/连携）；
   同菜单「移除全部召唤兽技能」清理。技能清单按 defName 前缀自动扫描，
   新批次落地后在 `SummonBossDebugActions.SummonPrefixes` 追加前缀即可。
