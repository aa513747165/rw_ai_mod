# MMT 超凡收藏体系设计文档（20 基因 + 20 植入物 + 20 圣物 + 2 线索）

本文档为**手写设计文档**（非 `docs/` 自动生成物）。其中 XML、82 张占位贴图与贴图提示词文档由 `tools/build_mmt_collectibles.py` 生成，修改数值与条目请改该脚本数据表后重跑。

## 1. 定位与核心规则

- **纯收藏不可制造**：
  - 基因以「超凡基因液」物品掉落；基因与基因液均为可选软依赖 **Biotech** 内容（`About.xml` 只加 `loadAfter`，不进 `modDependencies`；XML 节点全部带 `MayRequire="Ludeon.RimWorld.Biotech"`）。未装 Biotech 时基因/基因液不加载也不掉落，植入物与圣物照常掉落。
  - 基因液、植入物、圣物、线索全部 `tradeability=None`（不可向商人买卖获取），物品本身无 `<recipeMaker>`、无 `<costList>`，全库也没有任何配方把它们作为 `<products>` 产出（校验器全局扫描保证）。
  - 植入物安装/取出是医疗手术而非制造：安装继承原版 `SurgeryInstallImplantBase`（`Recipe_InstallImplant`，不替换器官本体），耗材药品×1 + 植入物×1，医疗技能 8，无研究前置；取出继承 `SurgeryRemoveImplantBase`，由 Hediff `spawnThingOnRemoved` 完好归还物品。
- **EDL S 级才出现**：
  - `GuildQuestRank.Names = { "F","E","D","C","B","A","S","SS","SSS" }`，**S 对应索引 6**。全局配置 `MMT_CollectibleConfig.minDropTierIndex = 6`。
  - 所有掉落渠道与圣物线索解读都先检查 `ProgressionProfile.TierOf(Find.AnyPlayerHomeMap).tierIndex >= 6`。低于 S 一律不掉落、不抽池、线索解读失败且**不消耗线索**。
  - 单品 `minRank` 在 6（S 入池，默认）/ 7（SS 入池，标 `[SS]`）之间过滤；掉落抽取与线索抽圣物都按 `minRank <= currentTierIndex` 过滤。
- **基因可无损提取复用**：
  - 基因液使用原版 `CompProperties_Usable` + `CompProperties_Targetable`（`CompTargetable_SinglePawn`）+ 自定义 `CompTargetEffect_ImplantArchiteGene`，效果与 `MechSerumResurrector` 同构。
  - 对目标调用 `pawn.genes.AddGene(geneDef, xenogene: true)` 直接植入异种基因，免超凡胶囊。目标已拥有该基因、无基因系统或已死亡时**不植入也不销毁基因液**（销毁完全由 `DoEffectOn` 成功分支自己控制，不用 `CompUseEffectDestroySelf`）。
  - 基因自带常驻按钮「提取超凡基因液」（确认框后执行）：`pawn.genes.RemoveGene`（原版自动收回 `GeneDef.abilities` 授予的能力）→ 生成对应基因液优先放回本人背包、其次脚边或所在商队。重新植入后 `PostAdd` 将充能重置为满值（即「重灌满能量」，设计上有意如此）。
- **基因/植入物能力归属**：冷却型 `AbilityDef` 通过 `GeneDef.abilities` 授予基因；基因被移除时原版自动移除能力。植入物的主动能力走 `Hediff_ArchiteImplant.GetGizmos()`（与 MMT `HediffBerserkGizmo` 同模式），不占能力栏也不依赖灵能。

## 2. 三种效果承载与三种次数模式

### 2.1 三种承载方式

1. **纯 XML 被动**：`GeneDef` 原生字段（`statOffsets`/`statFactors`/`capMods`/`biostatMet`/`ignoreDarkness`/`socialFightChanceFactor` 等，StatDef 严格走白名单防拼写错误）与植入物 `HediffDef` 的 `stages` 属性。
2. **冷却型能力（无限次）**：全部继承自建抽象 `MMT_ArchiteAbilityBase`，**严禁继承 `PsycastBase`**，不挂 Psyfocus/Entropy/HemogenCost 组件，非灵能者、非血族均可直接施放。
   - 跳跃统一用原版 `Verb_CastAbilityJump` + `jobDef=CastJump`（照 `Longjump` 去掉血源消耗组件），跨地形稳定可靠。
   - 植入物/圣物的自定义主动效果走 `ArchiteEffectRunner` 原语组合（25 个枚举原语，`Combo` 顺序组合 + `RandomPool` 按权重递归抽子效果），数值全部写在 XML `ArchiteEffectSpec`。
3. **共享充能池**：一个基因或一个植入物只有一个主充能池（`charges` / `maxCharges` / `ticksUntilRecharge` 随 `ExposeData` 序列化），多个主动按钮 `actions` 共用该池，每个按钮可配自己的 `cost`（默认 1）。

### 2.2 三种次数模式

| 模式 | 代表物品 | 行为 |
|---|---|---|
| 自动回充池 | 归乡跃迁基因、羁绊跃迁器、丰饶圣杯、衔尾蛇指环、创世摇篮等 | `maxCharges` 上限，按 `rechargeTicks` 逐格回充；指环/神像类免死与主动按钮共享同一池 |
| 能量结晶材料充能 | 家园信标核心（结晶×3/次）、泰坦守护炉心（×5）、天基打击信标（×6）、日冕核心（×4）、世界熔炉碎片（×8） | 不自动回充或兼配；点击「材料充能」按钮从使用者背包或周围 5 格地面扣材料充次数（纯被动免死的家园信标核心也会显示材料充能按钮） |
| 一次性耗尽即毁 | 不灭神像、命运骰子（6 次）、远古星盘、潘多拉魔核（5 次） | `destroyOnEmpty=true`，次数耗尽后标 `pendingDestroy`，由 Rare tick（≤250 tick）或按钮回调末尾 `FlushPendingDestroy` 安全销毁（避免在 Kill 拦截或 gizmo 枚举中直接 Destroy） |

另外有**纯被动无次数**型：灵盾基因（120 盾，每 30 秒回 15 盾）、棱镜反伤甲（反伤 35%，单次上限 120，`[ThreadStatic]` 递归锁防互弹）、超速凝血基因、相位闪烁受击被动（25% 概率，20 秒内置 CD）等。

## 3. 默认稀有掉率与渠道（`MMT_Collectibles_Config.xml` 可改）

统一前置：设置 `collectiblesEnabled` 开启（默认开）且殖民地 EDL ≥ S。乘设置 `collectibleDropChanceFactor`（默认 ×1.0，只乘收藏物概率，线索概率独立）：

| 渠道 | 附加条件 | 基因液/植入物概率 | 圣物线索概率 |
|---|---|---|---|
| 普通敌人击杀（非迷宫、非玩家派系、人形） | EDL ≥ S | 0.15% | 0.05%（普通线索） |
| 精英敌人击杀（`AffixesOf` 非空） | EDL ≥ S | 1.0% | 0.25%（普通为主，EDL≥SS 部分远古） |
| Boss 击杀（`BossRankOf >= 0`） | EDL ≥ S 且按 Boss 位阶数组 | F~A 0%；S 20%、SS 35%、SSS 50%（数组索引 0~8） | 15%（普通/远古各半，SS 起远古占 67%） |
| 副本宝库（`SitePartWorker_MMT_Dungeon.SpawnRewards` 末尾） | EDL ≥ S 且副本档位 `tier >= 2` | 20% 抽 1 件 | 8%（EDL≥SS 时一半概率远古线索） |
| 迷宫普通层（`OnFloorCleared`） | EDL ≥ S 且层数 ≥ 10，且 `mazeCollectibleFreeOfBudget` 开启 | 4% 起，每 10 层 +1%，上限 12% | 不掉线索 |
| 迷宫 BOSS 层（每 10 层） | 同上（层数天然 ≥10） | 35% 1 件 | 20%（≥30 层时远古占一半） |
| 世界 Boss 空投（`WorldBoss.GiveReward`） | EDL ≥ S | 额外 40% | 额外 40%（远古占 50%） |
| 远古军械库完成（`QuestPart_MMTAncientArmory` 奖励列表） | EDL ≥ S | 额外 40% | 保底 1 个远古线索 |

- 迷宫额外掉落默认免预算（不占清层总预算 `V(N)`，也不受 `MazeLootTechGate` 科技过滤影响）。设置项 `mazeCollectibleFreeOfBudget` 关闭时**不额外掉落迷宫收藏**，保持迷宫预算纯净。
- 迷宫敌人击杀本身不掉落（击杀 Postfix 排除 `MMTMazeBridge.IsMazeMap`），只走迷宫层数清层奖励，防止靠刷怪绕过层数门槛。
- 击杀掉落用 `thingIDNumber` 有界队列（4096）去重，避免世界 Boss 等多次回调重复掉。
- 基因池 vs 植入物池大类权重默认 1:1（`genePoolWeight` / `implantPoolWeight`），内部按来源权重 `enemyWeight/eliteWeight/bossWeight/dungeonWeight/mazeWeight/worldBossWeight/armoryWeight` 加权；`minRank=7` 的单品池内权重压到 0.35~0.4 更稀有。

## 4. 超凡基因 20 件（`MMT_Gene_*` / `MMT_GeneVial_*`）

所有基因 `selectionWeight=0`、`canGenerateInGeneSet=false`、`displayCategory=Archite`（不混入随机异种人/开局池），图标独立占位图，`biostatArc=1~2`。基因信息在非 XML 被动项上还写了 `customEffectDescriptions` 便于在基因面板直接查看。

| # | 名称（defName 后缀） | 核心效果 | 次数/冷却 | 入池 |
|---|---|---|---|---|
| 1 | 凤凰涅槃基因 `ArchitePhoenix` | 被动免死原地半恢复（`cheatDeathKind=1`） | 1 次，5 天回充 | S |
| 2 | 归乡跃迁基因 `ArchiteHomeward` | 主动跨图传回主基地 | 共享 2 次，2 天回 1 | S |
| 3 | 羁绊跃迁基因 `ArchiteBond` | 主动选队友传送到其身边 | 共享 2 次，3 天回 1 | S |
| 4 | 超凡自给基因 `ArchiteSustenance` | 一键三需求全满；被动代谢 +4、睡意 ×0.8；另授灵能专注冷却能力 | 补给 2 次/1.5 天；专注 5 分钟冷却无限次 | S |
| 5 | 灵感缪斯基因 `ArchiteMuse` | 「缪斯启迪」随机灵感 + 60 秒专注 | 2.5 天冷却无限次 | S |
| 6 | 超速凝血基因 `ArchiteClotting` | 愈合 ×4、免疫 ×1.5、周期自动清失血减轻伤 | 纯被动 | S |
| 7 | 不朽壁垒基因 `ArchiteBulwark` | 承伤 ×0.75、利/钝护甲 +0.08、痛阈 +0.15 | 纯被动 | S |
| 8 | 残影疾行基因 `ArchiteBlurRunner` | 移速加成与闪避 +0.08 + 22 格无视视线跳跃 | 跳跃 20 秒冷却无限次 | S |
| 9 | 超凡禅静基因 `ArchiteSerene` | 社交斗殴/攻击崩溃/越狱倾向归零，睡意与娱乐消耗大降 | 纯被动 | S |
| 10 | 神匠灵智基因 `ArchiteGenius` | 学习 ×1.6、工作 ×1.35、研究 ×1.5、无视黑暗 | 纯被动 | S |
| 11 | 鹰眼全视基因 `ArchiteNightEye` | 无视黑暗、视野上限 ×1.2、远/中射击 ×1.3/×1.15 | 纯被动 | S |
| 12 | 钢化肌骨基因 `ArchiteTitanSkin` | 三防自然护甲加成、负重 +50 | 纯被动 | S |
| 13 | 龙息烈焰基因 `ArchitePyroGland` | 「龙息喷火」扇形火焰流 | 42 秒冷却无限次 | S |
| 14 | 蚀骨酸雾基因 `ArchiteAcidGland` | 「蚀骨酸雾」12 格酸液腐蚀 | 5 分钟冷却无限次 | S |
| 15 | 折光隐身基因 `ArchiteInvisibility` | 「折光隐身」12 秒隐身 | 70 秒冷却无限次 | S |
| 16 | 浮空掠影基因 `ArchiteSkyLeap` | 24 格无视视线远跳 + 移速 +0.2 | 15 秒冷却无限次 | S |
| 17 | 血源复苏基因 `ArchiteBloodResurrect` | 「血源复苏」接触复活尸体（无血源消耗，沿用原版风险） | 15 天冷却无限次 | S |
| 18 | 点金炼化基因 `ArchiteAlchemy` | 「点金炼化」远程将钢/钢渣转化为玻璃钢/金/铀/生化铁 | 约 1.67 天冷却无限次 | S |
| 19 | 超凡灵盾基因 `ArchiteAegis` | 120 点伤害吸收灵盾 + 每 30 秒回 15 盾 + 移速 +0.1 | 被动自回充 | S |
| 20 | 虚空织造基因 `ArchiteVoidWeaver` | ①自身+周围 8 格队友回主基地；②带周围最多 5 名队友本图跃迁；另授十字拔地造墙（3 分钟冷却） | 共享 3 次/2 天回 1 | **SS** |

## 5. 超凡植入物 20 件（物品 `MMT_Implant_*` / Hediff `MMT_Hediff_Implant_*`）

| # | 名称（后缀） | 部位 | 核心效果 | 次数与充能 | 入池 |
|---|---|---|---|---|---|
| 1 | 家园信标核心 `HomeBeaconCore` | Brain | 免死恢复并立即跨图回主基地 | 1 次不自动回充，结晶×3 充 1 次，不毁 | S |
| 2 | 羁绊跃迁器 `SoulLinkTeleporter` | Brain | 双按钮：去队友身边 / 召唤队友来 | 共享 2 次，2.5 天回 1 | S |
| 3 | 维生合成仪 `SomaSynthesizer` | Torso | 一键饱食清饥饿病；饥饿<30% 时自动进食 | 共享 3 次，1 天回 1 | S |
| 4 | 静滞休眠节点 `StasisSleepNode` | Brain | 一键清醒拉满 + 焕醒增益；被动睡意 ×0.5 | 共享 3 次，1.5 天回 1 | S |
| 5 | 欢愉共鸣器 `JoyResonator` | Brain | 一键自身与周围 5 格娱乐全满 +15 心情；被动娱乐消耗 ×0.5 | 共享 3 次，1.5 天回 1 | S |
| 6 | 清心冥想芯片 `MindClarityChip` | Brain | 清最多 5 条负心情 + 随机灵感 | 共享 2 次，2 天回 1 | S |
| 7 | 相位闪烁脊椎 `PhaseBlinkSpine` | Spine | 主动 12 格随机瞬移 + 受击 25% 概率被动闪烁 | 主动共享 4 次，1 天回 1；被动内置 20 秒 CD 免费 | S |
| 8 | 泰坦守护炉心 `TitanAegisHeart` | Heart | 周围 8 格常驻微减伤光环；主动 25 秒 30% 强减伤 | 3 次不自动回充，结晶×5 充 1 | S |
| 9 | 生态穹顶核心 `ClimateDomeCore` | Torso | 驱散天灾切晴朗 / 祈雨；被动舒适温度 ±15℃ | 共享 3 次，2 天回 1 | S |
| 10 | 纳米重构核心 `NanoforgeCore` | Torso | 修满周围 25 格己方建筑 + 自身装备耐久 | 共享 3 次，3 天回 1 | S |
| 11 | 超压造血泵 `SanguinePump` | Heart | 主动降 85% 失血；被动造血、免疫 ×1.5 | 共享 3 次，2 天回 1 | S |
| 12 | 超频运动脊椎 `OverclockSpine` | Spine | 自身与周围 6 格队友 60 秒超频增益 | 共享 3 次，2 天回 1 | S |
| 13 | 支配脉冲核心 `DominationPulseCore` | Brain | 周围 10 格敌人 50% 狂暴或眩晕，Boss 短晕 | 共享 3 次，3 天回 1（无敌不扣） | S |
| 14 | 时滞力场发生器 `StasisFieldEmitter` | Torso | 周围 10 格纯定身 5 秒（Boss 2.5 秒）不狂暴 | 共享 2 次，4 天回 1（无敌不扣） | S |
| 15 | 电磁震荡核心 `EMPDisruptorCore` | Torso | 半径 12 格 EMP 爆炸 + 机械额外瘫痪 5 秒 | 共享 3 次，3 天回 1 | S |
| 16 | 磁力收纳核心 `MagneticRetrieverCore` | Torso | 周围 20 格地面散落物品磁力聚到脚下 | 共享 4 次，1 天回 1 | S |
| 17 | 神经灌注芯片 `NeuralSkillInjector` | Brain | 一键给自身注入 8000 历练 XP | 共享 2 次，7 天回 1 | S |
| 18 | 纳米医疗核心 `AutoMedRegenerator` | Heart | 周围 6 格深度治疗 + 愈合加速 buff | 共享 2 次，4 天回 1 | S |
| 19 | 棱镜反伤甲 `ThornReflectorShell` | Torso | 反伤 35% + 自然护甲 +0.06 | 纯被动（带防互弹锁） | S |
| 20 | 天基打击信标 `OrbitalStrikeUplink` | Brain | 自动索敌降下 4 处轨道轰炸（避开自身 8 格内近身区） | 3 次不自动回充，结晶×6 充 1 | **SS** |

## 6. 特殊圣物 20 件与圣物线索寻宝

### 6.1 圣物池

圣物放在殖民者背包中，选中该殖民者底部直接出现主动按钮（`Pawn.GetGizmos` Postfix 注入，不走 `UseItem` Job 寻路，跨图传送立即生效）；免死类同时直接由 `Pawn.Kill` Prefix（`Priority.First` 先于生命备份核心 `StateBackup`）读取背包内圣物充能组件判定。只有己方派系 pawn 触发免死/灵盾/反伤。

**普通圣物池 `relicTier=1`（12 件，寻宝 1 阶段）**：丰饶圣杯（全队三需求全满+16 心情，4 次/3 天）、梦神星枕（周围休息满+清负心情+美梦心情，4 次/2 天）、归乡圣石（主动群体归乡与携带者免死归乡**共用** 1 次池，10 天回 1 不毁）、聚友号角（双向跨图找队友，3 次/5 天）、不灭神像（背包免死原地半恢复后碎裂，1 次不毁不回充）、命运骰子（6 种赐福权重池含普通线索，6 次耗尽碎裂）、日冕核心（3 处日冕轰炸，5 次结晶×4 充 1）、翠神丰穰角（本图作物全催熟，4 次/4 天）、极光瓶（驱天灾+全员极光心情与焕醒，3 次/4 天）、贤者之石碎片（150 钢点成贵重材料、单次上限 16 次炼化，3 次/2 天）、迁徙圣钟（本图倒地/重伤<50% 队友传回主基地，2 次/6 天）、先贤智慧圣典（周围 15 格 +6000 历练 XP 与顿悟，3 次/5 天）。全部 `minRank=6`（S）。

**远古圣物池 `relicTier=2`（8 件，寻宝 2 阶段）**：
- 永恒沙漏（周围 20 格四合一时光回溯，1 次/15 天回充不毁）— S
- 远古星盘（世界地图生成一座 V 档圣所秘宝库据点并发坐标信件+现场空投 2 件高阶装备与结晶贺礼，星盘碎裂，1 次不回充）— S
- 世界熔炉碎片（选一件穿戴/背包武器防具做只升不降重铸+升级+修满，`LootRoll.UpgradeGearOnly` + `UpgradeGearLevelOnly`；结晶×8 充 1）— S
- 统御王冠（敌群压制 + 队友统御增益，4 次/2 天）— S
- 天穹宝库罗盘（空投 3 件 Band5 大师/传奇强化装备与结晶/碎晶/数据核心/凭证；**绝不含圣物与线索**；2 次/10 天）— S
- 潘多拉魔核（85% 超级赐福 / 15% 仅眩晕+心情的轻微反噬；5 次耗尽碎裂）— S
- 衔尾蛇指环（背包免死并原地**满状态涅槃**，指环不毁；1 次/7 天回充）— **SS（`minRank=7`）**
- 创世摇篮（五重创生神迹 Combo，1 次/30 天回充不毁）— **SS（`minRank=7`）**

### 6.2 线索道具与寻宝任务流程

线索物品：`MMT_RelicClueCommon` 圣物线索（`stackLimit=20`，只抽 12 件普通池）与 `MMT_RelicClueAncient` 远古圣物线索（`stackLimit=20`，只抽 8 件远古池）。

- 解读通过 `CompUseEffect_RelicClue`（`CompProperties_UseEffectRelicClue` 配 `relicTier`）走 `RelicHuntManager.TryStartFromClue`：
  1. 检查设置 `relicQuestsEnabled`（默认开）与当前 EDL ≥ S。
  2. 按 `relicTier` 与 `minRank <= 当前 EDL 索引` 过滤后按 `questWeight` 抽目标圣物；池空（例如 S 级时过滤掉了 SS 款但池内仍有 6 件 S 远古圣物，一般不会空）直接返回失败。
  3. **先在主基地附近世界格真实生成第 1 处圣所据点**（`DungeonSiteGen.GenerateDungeonSite`，SitePart `MMT_SitePart_RelicSanctum`），成功后才建 `Quest`（`Quest.MakeRaw` + `EnsureQuestRoot` 防空壳 root NRE + `QuestPart_Delay` 超时信号：普通 30 天、远古 45 天）→ `Find.QuestManager.Add` → `quest.Accept(null)` → 发信带 `LookTargets`。
  4. 只有任务与据点真实创建成功才 `SplitOff(1).Destroy()` 扣 1 个线索；任何一步失败（低于 S、开关关闭、池空、据点未生成、异常）都不扣线索，异常时清理已建空任务与据点。
- **任务流转**（`GameComponent_MMTRelicHunt` 每 250 tick 驱动，字段全部 `ExposeData`）：
  - 圣所 SitePart 故意**不挂 `MMT_ExplorationSite` 标签**，因此不会被深空扫描/公会随机委托池扫到，只能由线索或星盘产出；宝库奖励仍走 `StockpileRewardExtension` 与 `SpawnRewards`（圣所档位 ≥2 所以宝库内也会额外掷超凡收藏，属于探索惊喜）。
  - 非最终阶段：进入地图记录 `sawHostiles`，当 `sawHostiles && !AnyHostileActiveThreatToPlayer` 时 `stage++`、生成下一处圣所、发推进信并空投少量结晶犒赏到主基地；**旧圣所保留在世界地图上供玩家自由搜刮**（不销毁、不强制玩家撤离）。若生成下一处失败则任务判失败。
  - 最终阶段：地图生成后自动在宝库中心安全格放置目标圣物并记引用；完成条件 = `sawHostiles` 且当前无敌方活动威胁 **且玩家已持有该圣物**。持有判定覆盖己方殖民者背包、己方商队库存（`CaravanInventoryUtility.AllInventoryItems`）以及己方主基地地面库存（放下入库也算拿到）。
  - 完成：空投能量结晶 4~8、初级凭证碎片 1~3、35% 概率初级凭证 1 张，发成功信，`quest.End(QuestEndOutcome.Success, false)`（`done=true` 防重入）。
  - 失败：超时信号或当前目标圣所被摧毁/消失 → 发失败信并 `quest.End(QuestEndOutcome.Fail, false)`。玩家也可直接用原版任务界面的放弃按钮放弃。

## 7. 防刷与底层护栏

- `DropLoot` 物品池**禁止掉落任何 `MMT_Relic_*` 圣物**，且禁止直接掉 `MMT_RelicClueAncient` 远古线索（普通线索仅命运骰子 8/92 权重的小奖，掷一次还要打一场副本才拿得到圣物，不构成圣物生圣物的永动）。校验器强制断言。
- 圣所奖励 `SpawnRewards` 末尾追加的收藏 bonus 不改 `tieredRewards` 数值，不影响迷宫 BOSS 层巢穴预算核算。
- 反伤 `inReflect` 线程锁防止双方都有反伤时死循环；眩晕对 Boss 单独短时长分支；轨道轰炸强制选离使用者 ≥8 格目标并优先落敌群，避免炸死自己。
- 免死只对玩家派系（或玩家控制殖民者）生效，不会让高阶敌对 Boss 携带掉落池逻辑时白赚免死。
- 灵盾吸收挂在 `PreApplyDamage`（优先级 300，排在外层护盾与防具减伤补丁之后），EMP 伤害不被灵盾抵消；承伤类被动受 MMT `IsekaiStatCapBridge` 的承伤下限 0.2 全局护栏保护。
- 自定义限时增益统一使用 `HediffWithComps` + 自写 `HediffComp_MMTDuration`（`durationTicks` 序列化倒计时，到期 `RemoveHediff`），与能力给的 `PsychicFocus`/`PsychicInvisibility` 原版消失机制分开，互不干扰。

## 8. 设置项与 Mod 设置窗口

设置窗口新增「超凡收藏与圣物」分组（`MyModeTestMod.cs`，`viewHeight` 上调至 3700 基准，`MMTSettings` 带默认值并写入 `ExposeData` 与 `ResetToDefaults`）：

| 设置字段 | 默认 | 说明 |
|---|---|---|
| `collectiblesEnabled` | true | 超凡基因液/植入物掉落总开关（也控制线索渠道总门槛，已植入效果不受影响） |
| `collectibleDropChanceFactor` | 1.0 | 收藏物掉落概率倍率（0~3，只乘收藏物，不乘线索） |
| `relicQuestsEnabled` | true | 圣物线索寻宝任务开关（关闭时线索不能用、不掉线索且不扣道具） |
| `mazeCollectibleFreeOfBudget` | true | 迷宫超凡收藏额外掉落开关（关闭则不额外掉落，保持清层预算纯净） |

## 9. 参考过的 Steam 模组设计（仅借鉴机制，零程序集/Def 依赖）

- **Vanilla Quests Expanded - Ancients**（Vanilla Expanded，源码 `https://github.com/Vanilla-Expanded/VanillaQuestsExpanded-Ancients`）：远古超凡基因里的残影疾行、超速凝血、钢化皮肤、平和禅静、精准视野、喷火等被动+能力范式，以及纯原版 `GeneDef` 字段与 `selectionWeight=0` 防随机生成的做法。
- **Expanded Archite Genes**（`https://github.com/KonradHeinser/ExpandedArchiteGenes`）：超凡代谢 `biostatMet`、情绪/欢愉自给思路。
- **Archotech Genetics / Archotech Expanded**、**Configurable Shield & Regeneration Genes**（Steam 创意工坊同名）：纳米护盾值 + 自回充、再生被动双核思路 → 灵盾基因与减伤炉心。
- **Alpha Genes**（Vanilla Expanded 系基因扩展，Steam 创意工坊同名）：多主动能力共用基因资源池的思路（本模组实现为共享次数池 + 每按钮 `cost`）。
- **Vanilla Races Expanded - Archon**（Steam 创意工坊同名）：维度跃迁/跨空间传送主题 → 羁绊跃迁、虚空星门与归乡圣石。
- **原版 DLC 自带能力**：Biotech `Resurrect`/`FireSpew`/`AcidSpray`/`Longjump`、Royalty `WordOfInspiration`/`Focus`/`Invisibility`/`Wallraise`、Anomaly `TransmuteSteel`（均读取 1.7 游戏目录 XML 原模板去掉 Psyfocus/HemogenCost 后改造）。

## 10. 代码与文件索引

- C# 目录 `Source/MyModeTest/Collectibles/`：
  - `CollectibleConfig.cs`：全局配置 Def、25 个 `ArchiteEffectKind` 枚举、`ArchiteEffectSpec`/`ArchiteActionEntry`、三系 `DefModExtension`（通用 `MMTCollectibleExtension`、基因/植入物充能扩展）、`IArchiteChargePool`。
  - `ArchiteChargeHelper.cs`：材料充能与回充共用算法、圣物 `CompArchiteCharges`、限时增益 `HediffComp_MMTDuration`、三类充能池适配器与按钮构建器。
  - `ArchiteEffectRunner.cs`：统一效果执行器（先执行后扣次数；选队友/选装备菜单在回调确认后再扣次数）。
  - `ArchiteTeleportUtility.cs`：跨图传送（自动脱离商队、空商队清理、安全落点）、队友列表构建。
  - `ArchiteGene.cs`：`ArchiteGene : Gene`（充能/灵盾/凝血 Tick、主动按钮、提取基因液确认框）与基因液 `CompTargetEffect_ImplantArchiteGene`。
  - `Hediff_ArchiteImplant.cs`：植入物 Hediff（充能、被动进食/造血/光环、gizmo）。
  - `CollectibleCheatDeath.cs`：免死 `Kill` Prefix（Priority.First）、灵盾 `PreApplyDamage` 吸收、反伤与相位闪烁 `PostApplyDamage`。
  - `ArchiteRelics.cs`：圣物背包 gizmo 注入补丁。
  - `RelicHuntQuest.cs`：线索 `CompUseEffect`、寻宝启动器、`QuestPart_MMTRelicHunt` 与驱动 `GameComponent_MMTRelicHunt`。
  - `CollectibleDrop.cs`：击杀掉落 Postfix 与副本/迷宫/世界 Boss/军械库掉落辅助、掉落池抽取。
- 生成器：`tools/build_mmt_collectibles.py`（支持 `--check`）。
- 校验：`tools/validate/collectibles.py`（套件名 `collectibles`）。
- 贴图：`1.7/Textures/Things/Item/MMT/Collectibles/{Genes,Vials,Implants,Relics}/` 共 82 张终稿 PNG（`final` 目录 128×128 RGBA 低分辨率版本，原尺寸导入未缩放未压缩宽高，左下角 AI 生成水印已精准清除）；提示词文档 `docs/mmt-collectibles-texture-prompts.md`（82 张全部标注 `【已出图】`）。生成器 `tools/build_mmt_collectibles.py` 已改为**绝不覆盖已有 PNG**（只在缺失时补占位图）。

## 11. 验证记录

- `dotnet build Source/MyModeTest/MyModeTest.csproj`：0 错误通过（5 个警告均为项目原有未使用字段/过时提示）。
- `python tools/validate_new.py collectibles`：通过（数量、1 对 1 互指、无制造/无产品产出、白名单 StatDef、能力无灵能/血源消耗、效果引用存在、防滚圣物断言、充能一致性、About.xml Biotech 软依赖、82 张贴图存在与按钮图标存在、C# 接线断言）。
- 生成器 `--check`：通过（12 个 XML 字节级幂等一致 + 82 张终稿 PNG 齐全有效；重跑生成器不会覆盖终稿贴图）。
- 终稿贴图：用户提供的 `final` 目录 82 张 128×128 RGBA 低分辨率成品图已全部覆盖进项目对应目录（文件名与 `iconPath`/`texPath` 一一对应），背景全透明，左下角 AI 生成水印已通过精确模板掩膜与邻近彩色像素修补清除。
- 全量 `validate_new.py` 其余套件逐跑结果：除两个与本次改动无关的既有失败外全部通过：
  1. `moboss`：外部 MO 创意工坊文件 `Summons_Creatures.xml` 实际解析 58 只，生成器预期 60 只（外部工坊版本漂移）；
  2. `research`：既有陷阱研究 `MMT_TrapTrickery` 在 `tools/apply_research_layout.py` 缺少坐标（本次未新增或修改任何研究项目）。
  （旧链冻结脚本 `validate_mod.py all` 本身引用已迁移的旧路径 `Source/MyModeTest/MyModeTestMod.cs` 会直接报缺文件，属于冻结脚本既有状态。）
- **尚未在 RimWorld 实机内运行测试**：贴图终稿已全部就位，建议在 RimWorld 中开 Debug 模式用 `Add to stockpile` 刷入基因液、植入物、圣物与线索实测游戏内图标显示、植入/提取、免死回城与寻宝流程。
