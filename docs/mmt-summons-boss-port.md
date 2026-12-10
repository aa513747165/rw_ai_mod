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

**2026-12-10 全部完结**：10 只召唤兽 Boss 全部落地（Varkhan/Isharu/Saryth/冬之姐妹双子/
Eiravel/Ordrahm/Aeloth/Kaethros/Raizan/Azrakh），编译 0 错误 + `validate_new.py summonbosses` 全绿。
游戏内实测见文末手动测试清单。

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

### ✅ 批次 2 · Isharu 远古守护者（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 咬颚/双爪 | 种族近战工具 ×3 | Bite 32/1.8s/AP0.55 + Scratch 22×2/1.4s/AP0.3 |
| Special 守护射线 | 新框架 `SkillSweepBeam.cs`（第二十九步：扫掠光束，扇形内 -20°→+20° 扫掠，每人只中一次） | Blunt 34/AP0.6/射程24/半角20°/扫掠1.02s；CD 15s |
| Ecstasy 天国审判 | 新框架 `SummonBoss/JudgmentSpears.cs`（符咒法阵 3s 预警→锁定圈内敌人→光矛每 0.12s 一支逐一点名，北偏高空压落） | Blunt 75/AP1.0/r12/射程45；Boss 化 CD 15000 tick（原作 Ecstasy 充满+修养2天） |
| Nature 圣愈之光 | `SkillHeal` 扩展 `healAmountPerHealthScale`（40×体型池）；Boss 侧新 comp `SummonHealPulse.cs` 战斗中自动施放（AI 无法瞄准友方技能，不进 ThinkTree），玩家侧同名技能手动施放 | 40×HealthScale/r9；CD 15000 tick（原作一致） |

- 渲染树 Aura+Glow 双叠层、Glower 光源（125,104,62）、登场音/震屏已复刻；
  未移植：PresenceExtension 天光柱+光尘（环境演出，低优先）、Nature 基地光环（外围机制）。
- `SummonBossDebugActions.SummonPrefixes` 已加 `MMT_BossIsharu_`；召唤器白名单已登记 `MMT_BossIsharu`。

### ✅ 批次 3 · Saryth 风暴使者（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 雷杖 | 新框架 `SummonBoss/StormLightning.cs`（`MMTBoltUtil` 折线闪电绘制 + 必中单发 Zap） | Burn 34/AP0.5/射程14，必中无弹体；CD 2.2s |
| Special 球状闪电 | `Thing_MMTStormNova`（蓄能 2s 收拢光环 → 自身 r12 全体同时落雷，EMP 先行） | Burn 26/AP0.5/r12 + EMP 8；CD 18s |
| Ecstasy 雷暴 | `Thing_MMTThunderstorm`（天气切雷雨 → 云聚 6.4s → 每 0.12s 点名天雷 → 9.8s 全体放电带 EMP 12 → 12.5s 天气还原；相位/原天气进存档） | Burn 45/AP0.8/r11/射程40；Boss 化 CD 15000 tick |

- 目标口径复刻原作 `StormTargets`：敌对 pawn + 敌对炮塔（EMP 对机械/炮塔压制）。
- 音效：`MMT_SummonZap`（复刻原作 Zap=充能长枪+雷声双音轨）；雷暴演出音原作即指向
  Isharu/Ecstasy 的 ogg（疑似原作笔误，保留原作听感）。
- 未移植：浸湿雷伤×1.5（`Wetness.Conduct`，随 Kaethros 批次统一接入，Zap 已留 TODO）；
  Nature 充电光环（外围机制）、杖尖电弧环境粒子（StaffExtension，低优先）。

### ✅ 批次 4 · 冬之姐妹双子（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| 冰封/碎冰核心 | 新框架 `SummonBoss/FrostMagic.cs`：`MMTFrostUtil`（Freeze=冰封 hediff 720tick+同时长眩晕+冰块实体；Shatter=破冰 40/AP0.6）；冰块实体 `Thing_MMTFrozenBlock` 跟随目标绘制 IceBlock 贴图 | Frozen 720tick；Shatter 40/AP0.6 |
| Seylune Special 冰封 | `CompProperties_MMTFrostBind`（霜束+封印） | 12s 封印；CD 20s，射程 20 |
| Vaelith Special 冰川坠落 | `Thing_MMTGlacierFall`（复刻原作 Plan：7 小块环绕错峰+中央大块收尾，坠落/滞留自绘） | 26/AP0.4/小块 r1.7/大块 r4.5 + 眩晕 90tick + 碎冰；CD 18s，射程 26 |
| Vaelith Nature 冰环新星 | `CompProperties_MMTChillNova`（r9 寒颤 hediff -40% 移速） | 600tick 减速；CD 15s |
| 双子 Ecstasy 极夜 | `Thing_MMTPolarNight`（预警雪旋 → 每 0.07s 点名封印 30/AP1.0+冰封 → 每 0.05s 碎冰 60/AP1.0；另一位姐妹同图瞬移助阵） | r10/射程 45；Boss 化 CD 15000 tick |
| Vaelith 近战碎冰 | `DefModExtension_MMTMeleeProc` + `Patch_VerbMeleeAttack_MMTProc`（通用近战触发挂点，Kaethros 浸湿/Raizan 溅射后续复用） | 命中冰封目标立即碎冰 |

- 原作极夜要求双子在场；Boss 化允许单刷（妹妹缺席照放），同图则演出瞬移合体。
- 未移植：Nature 制冷/霜径水面结冰（外围机制）、雪尘环境粒子（PresenceExtension，低优先）；
  湿者冰封 18s（Wetness 连携，随 Kaethros 批次）。

### ✅ 批次 5 · Eiravel 生命使者（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 愈合 | `CompProperties_MMTSkillHeal`（healAmountPerHealthScale 25） | 25×体型/射程14；CD 4s |
| Special 翠绿脉冲 | `Thing_MMTVerdantPulse`（跟随施法者五波绿环） | 5波×10×体型/r8；CD 20s |
| Ecstasy 远古树 | `Thing_MMTElderTree`（主干+树冠 8 帧生长动画+发光层；波一 20 → 波二 35 → 波三全愈含止血清失血） | r15/射程40；Boss 化 CD 15000 tick |

- 治疗型 Boss 从不出手（canMeleeAttack false、蹄 1 伤）：治疗全走新 comp `CompMMTGroveKeeper`
  自动施放（远古树>脉冲>单愈），ThinkTree 只游走/回避近战；`MMTGroveUtil.HealFully` 复刻原作全愈。
- 未移植：Nature 花园光环/促生长/净息（外围机制）、脚步生花环境粒子。

### ✅ 批次 6 · Ordrahm 锻造龙（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 武器祝福 | `CompAbilityEffect_MMTForgeBlessing`（hediff `MMT_SummonForged`） | 近战×1.5/远程CD×0.7/命中+4/精度+4 40s/射程14；CD 5s |
| Special 钢甲新星 | `CompAbilityEffect_MMTAnvilWard`（hediff `MMT_SummonIronclad`） | 护甲+0.4利/+0.3钝/+0.3热 60s/r9；CD 20s |
| Ecstasy 刃风暴 | `Thing_MMTBladeStorm`（盘旋刀刃双波斩击+眩晕） | 双波各2×26 Stab/AP0.5/r12/射程40；Boss 化 CD 15000 tick |

- 战斗被动反伤：`DefModExtension_MMTThorns` + `Patch_Thing_TakeDamage_MMTThorns`
  （TakeDamage postfix，仅 2.5 格内近战反切 6+35%×承受伤害 Cut/AP0.3；双方均带反伤不互弹）。
- 友军祝福/钢甲 Boss 侧走新 comp `CompMMTForgeKeeper` 自动施放（战斗中 300tick 祝福、1200tick 钢甲）。
- 刃风暴刀刃视觉=原版十把近战武器贴图绕目标点盘旋（复刻原作 Forge.DrawBlade 思路），
  4.8s 收拢锁定 → 7.6s/9.8s 双波 → 12s 散场。
- 未移植：Nature 修理光环（外围机制）、Stride 脚步动画、BlowExtension 近战打击感粒子。

### ✅ 批次 7 · Aeloth 驭风者（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 风刃 | `Thing_MMTWindStreak`（风痕飞行命中单体） | 24 Cut/AP0.4/射程26；CD 4s |
| Special 风暴气流 | `Thing_MMTStormStream`（锥形气流逐个抛飞） | 22格/26°半角/抛6格 16 Blunt/AP0.2；CD 20s |
| Ecstasy 风暴 | `Thing_MMTTempestStorm`（四龙卷绕圈双波抛飞） | r11/4龙卷/抛4格 30 Blunt/AP0.2/射程40；Boss 化 CD 15000 tick |

- 抛飞统一走 `MMTKnockbackUtil`（原版 PawnFlyer+落地踉跄 180tick≈原作 WindThrow 落地眩晕
  150~210），`MMTKnockbackParams` 新增 `pushOrigin` 支持龙卷/气流原点推力。
- 龙卷轨道复刻原作 `Tempest.TornadoAt`（四股绕圈、奇偶反向、椭圆压扁 0.8）；
  视觉=三层错位旋转薄荷青光环（竖直 quad 不可渲染，按渲染硬约束走水平光环堆叠）+ 尘屑。
- 未移植：FlightExtension 载人飞行/SkyFlyer（外围运输机制）、RingExtension 符文环动画、
  Stride 悬浮摆动、Nature 开阔天空。

### ✅ 批次 8 · Kaethros 破浪者（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 近战浸湿 | `DefModExtension_MMTMeleeProc.soaks`（近战命中上浸湿 hediff `MMT_SummonSoaked`） | 浸湿 25s：不可燃/雷伤×1.5/冰控×1.5 |
| Special 水牢 | `Thing_MMTWaterPrison`（吸入+禁锢溺伤+爆裂甩出） | r8/拉速 lerp(7,2.5,dist/8)/溺伤 6×6/AP1.0/爆裂 14/AP0.5+眩晕60；CD 22s |
| Ecstasy 海啸 | `Thing_MMTTsunamiWave`（28 格宽浪带推进+拍落） | 前缘 55+推3格+眩晕90 / 拍落 35+灭火，均 AP0.6/射程40；Boss 化 CD 15000 tick |

- 浸湿连携全链接通：`MMTWetnessUtil.Conduct` 回填 Saryth 雷杖 Zap（湿者雷伤×1.5，原 TODO 关闭）；
  `MMTFrostUtil.Freeze` 接入湿者冰控×1.5（720→1080tick=18s）；浸湿即灭火（原作 Extinguish）。
- 拖拽/甩出/推人均为逐格传送（原作 WaterPrison.Carry 同口径），锁死位移 pawn 跳过。
- 未移植：Nature 召雨/闷熄火焰光环（外围机制）、Stride 波动、BlowExtension 打击感粒子。

### ✅ 批次 9 · Raizan 无主之刃（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 巨剑溅射 | `DefModExtension_MMTMeleeProc.cleave*`（近战命中点 r1.8 溅射） | 16 Cut/AP0.4 |
| Special 猛袭 | `Thing_MMTOnslaught`（冲锋瞬移+五连斩+终结击飞） | 冲锋0.25s/5×14 Cut/AP0.4/终结40 Blunt/AP0.6+抛4格/射程13；CD 20s |
| Ecstasy 刃旋斩 | `Thing_MMTBladeWhirl`（跟随施法者双旋，去原作报价机制） | 双旋 38→26.6 Cut/AP0.8 r14；Boss 化 CD 15000 tick |

- 冲锋/落点复刻原作 `Onslaught.Landing`（目标八邻空格最近一格）+ 逐格传送；
  终结击飞走 `MMTKnockbackUtil`（伤害 0 纯抛飞）。
- 未移植：MercenaryExtension 信任度/报价/解雇（外围佣兵机制）、Pose 战斗姿态贴图演出、
  RaizanSitting 坐姿、Nature 焚尸重燃。

### ✅ 批次 10 · Azrakh 锁链者（2026-12-10）

| 技能 | 还原 | 数值（原作） |
|---|---|---|
| Basic 深渊凝视 | `Thing_MMTGazeBeam`（光束视觉）+直击/溅射 | 42 Burn/AP0.6 + 溅射 18/r2.4/射程 44.9；CD 3s |
| Special 锁链束缚 | `Thing_MMTAbyssChains`（圈内束缚+锁链拖曳到身前） | r4.5 束缚 20s（移速×0.02）→0.8s 后拖到身前 6 格；CD 10s |
| Ecstasy 灭世 | `Thing_MMTWorldbreak`（赌博：冥握湮灭 vs 双发全图光束） | 50%+10%/被缚≤90%；湮灭 3×45 Burn/AP0.9 r12 / 光束 34/AP0.7+60%引燃+建筑 220/AP1.0+沿途纵火；Boss 化 CD 15000 tick |
| 被动 恐惧光环 | `CompMMTDreadAura`+`Thing_MMTDreadWave`（周期恐惧波） | 每 600tick 32 格/s 波，恐惧 hediff（移速×0.65/瞄准×1.5/视觉-0.2）8s，人类近 22 格 25%/远 6% 恐慌逃跑 |

- 站桩 Boss：`DefModExtension_MMTImmobile` 位移锁死+击退免疫（复用钢铁环垒同款），
  永不离开升起之地；ThinkTree 仍挂 AIFightEnemies/Wander 兜底（实际原地不动）。
- 光束/灭世打击敌我不分（仅免自身与同派系，对照原作 Worldbreak.BeamStrike）；
  原作束缚/拖拽两个指令 Boss 化合并为一键施放；HediffComp_AbyssHeld 自定义定身简化为
  statFactor MoveSpeed×0.02。
- 渲染树复刻原作：本体+深渊红 Glow(8,8) MoteGlow+伤口层；Glower (5,(150,25,35,0))；
  灭世演出音原作 clipPath 即指向 Isharu/Ecstasy（保留原作听感）。
- 未移植：PresenceExtension 热霾/余烬粒子、BlowExtension 打击感、AbyssExtension 眼部偏移、
  StrideExtension bob、AbyssPassage 自定义飞人（用原版 PawnFlyer）、Shade 阴影副本机制。

## 手动测试清单

1. Dev 模式放 Boss 召唤器 → 选「灰烬之王」→ 敌对生成：登场音+震屏+尘爆、发光叠层/光环渲染正常。
2. 观察 AI 施放：开场燃烧巨石（15s CD 循环）→ 巨石冷却间隙放末日星（预警圈→陨石→火柱喷发）。
3. 核对：巨石落地留石块、引燃地面；末日星敌我不分（波及 Boss 己方）；BossHud 血条正常。
4. 读档/再生成无红字（登场 comp 读档不重播）。
5. 玩家侧技能实测：Dev 调试菜单「MMT 召唤兽 → 授予全部召唤兽技能（选中小人）」，
   选中殖民者一键获得全部已移植技能（手动瞄准施放，验证 AoE 预览/伤害/连携）；
   同菜单「移除全部召唤兽技能」清理。技能清单按 defName 前缀自动扫描，
   新批次落地后在 `SummonBossDebugActions.SummonPrefixes` 追加前缀即可。
