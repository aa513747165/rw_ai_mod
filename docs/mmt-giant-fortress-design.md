# 钢铁环垒（三层机械要塞）Boss 设计卡

> 手工设计文档（非生成物）。MMT 第二个 GCF 巨兽 Boss，制作流程与字段规范见 `docs/mmt-gcf-boss-guide.md`，框架字段默认值见 `GiantCreatureFramework/1.7/AgentSkills/manuals/framework_capabilities_and_fields.md`。
> 概念来源：`三层机械要塞_科幻概念图.png`（外环防御墙+左右机关枪 → 中层导弹发射井 → 内层能量核心）。
> 状态：**待用户确认后实施**。

## 1. 概念与加载方式

- 名称：**钢铁环垒**（ThingDef `MMT_GiantFortress`，PawnKindDef `MMT_BossGiantFortress`，combatPower **950**，对标熔核巨像 900 档位）。
- 形态：固定环形机械要塞（**真正的不动 = `DefModExtension_MMTImmobile` 标记锁死**，`Patches/ImmobilePawn.cs`：TicksPerMove 双 getter 补丁顶到 1e6 tick/格 + 免疫击退位移；MoveSpeed=0 仅辅助——1.7 里 0 移速只是 450 tick/格的慢爬并非不动；`turnSpeedDegPerTick` 保留原地转向，不写走/转动画，刚性旋转；不碾压）。设计意图=站桩要塞。
- 加载：全部 Def 放 `GCFBoss/`（`IfModActive="sanguo.giantcreatureframework"` 条件挂载），GCF 缺席零红字；护盾逻辑 C# 在 MMT 主程序集（常载），无编译期 GCF 依赖。
- 整合：入 `MMT_SitePart_BossLair` 白名单补丁（同熔核巨像）；Boss 召唤器经 combatPower≥150 自动入选；MMT BossHud 自动上条。

## 2. 三阶段机制

阶段切换走 `CompProperties_GiantPhaseTransform`：血条打空不死 → 满血复活进下一阶段（换 rig/贴图/技能组），转阶段放爆炸+EMP，P3 死亡触发终爆。即"破坏外层"由换 rig 的贴图揭示表达。

| 阶段 | stageId | 名称（Keyed） | rig | 外观 | 主要输出 | 节奏 |
| --- | --- | --- | --- | --- | --- | --- |
| P1 | P1 | 第一阶段·外环壁垒 | `MMT_FortressRig_P1` | 完整环形防御墙+闭合导弹井+旋转雷达 | **左右机关枪**（主 DPS，高射速弹幕）+ 导弹（长 CD 威慑） | 机枪 CD 2.2s；导弹 CD 15s |
| P2 | P2 | 第二阶段·导弹井阵 | `MMT_FortressRig_P2` | 外环残骸化、4 井全开 | **导弹频繁齐射**（4 井 Salvo） | 导弹 CD 4s、每井双发 |
| P3 | P3 | 第三阶段·核心过载 | `MMT_FortressRig_P3` | 核心暴露、青色反应堆辉光、6 门激光基座 | **多方位激光**（6 门 360° 分扇区齐射）+ 主光束技能 + **能量护盾** | 激光 CD 3s 错相；主光束 CD 30s |

转阶段参数：`triggerSummaryHealthThreshold 0.04`、`minStageDwellTicks 240`；P1→P2 爆炸半径 5.5/伤害 24/EMP 40，P2→P3 半径 6.2/伤害 30/EMP 60（机械要塞，EMP 主题贴合）；P3 `finalMeltdownRadius 9` / `finalMeltdownDamage 70`。

阶段修正（GiantPhaseStageDef）：P2 `healthScaleFactor 1.1`、辉光橙 `(1,0.6,0.15)`；P3 `healthScaleFactor 1.2`、`armorSharpOffset -0.15`/`armorBluntOffset -0.15`（核心外露更脆）、辉光青 `(0.3,0.9,1)`。三阶段均无移速修正。

## 3. 种族与基础数值（ThingDef）

- statBases：Mass 600、MoveSpeed **0**（辅助，真正锁死靠 DefModExtension_MMTImmobile，见 §1）、ArmorRating_Sharp 0.55 / Blunt 0.45 / Heat 0.8、Flammability 0、ToxicResistance 1、PsychicSensitivity 0。
- race：`body=MMT_GiantFortressBody`、`renderTree=GCF_GiantSkeletalRenderTree`、thinkTreeMain=`MMT_GiantFortress`、alwaysViolent、needsRest=false、foodType=None、baseBodySize 5.0、baseHealthScale 6.0、fleshType 沿用熔核巨像的构装风味（Insectoid 血肉风味+免疫感染+低流血）、tools 清空。
- comps：`CompProperties_GiantRig`(P1 rig) + `CompProperties_GiantPhaseTransform`（§2）+ `CompProperties_MMTBossShield`（§6，护盾仅 P3 生效由 rig 节点字段联动，详见 §6）。

## 4. 解剖（BodyDef `MMT_GiantFortressBody`）

基准血量对照熔核巨像（实际血量 ×baseHealthScale 6.0；部件非活体：alive=false、0 流血、0 永久伤）。

| BodyPartDef | label | hitPoints | 备注 |
| --- | --- | --- | --- |
| `MMT_FortressOuterWall` | 环形防御墙 | 120 | corePart，高护甲壳体 |
| `MMT_FortressCore` | 要塞核心 | 60 | **alive=true 致命件**，depth=Inside |
| `MMT_FortressTurret` | 机关枪炮塔 | 35 | 可断（断=封该侧机枪） |
| `MMT_FortressSilo` | 导弹发射井 | 40 | 可断 |
| `MMT_FortressLaser` | 激光发射器 | 30 | 可断（断=封该方向激光） |

BodyDef 树：corePart=外环墙（coverage 1.0），核心 Inside coverage 0.05；炮塔×2（customLabel 左/右）coverage 0.10 各；发射井×4（东北/西北/东南/西南）coverage 0.06 各；激光发射器×6 coverage 0.03 各。

## 5. 骨架节点（GiantRigDef ×3）

公共 rig 字段：`painImmune=true`、`onlyDieWhenCoreDestroyed=true`、`crushBuildingsAndTerrain=false`、无 walk/turn/melee 动画、`collisionPathCost 10000`、`hitCoverageThreshold 0.08`、`collisionCoverageThreshold 0.50`、`coreClearanceRadius 1`、healthBarDef 字段留空亦可（GCF 血条已被 MMT 屏蔽，留字段无害）。

贴图坐标：512×512 画布左上角原点；占位图阶段按下表标定，**终稿贴图出图后需按实图复核 pivot/socket**（同熔核巨像流程）。

### P1 `MMT_FortressRig_P1`（5 类 8 节点）

> 实现注记（2026-12-07）：三 rig 的 root 统一 `nodeId=hull`（贴图随阶段更换），变形/倒地/死亡动画只动 root 故可共享；下文 outer_ring/mid_layer/core 均为 hull 的各阶段形态。

| nodeId | 贴图 | drawSize | pivot | parentSocket(挂 hull) | 关键字段 |
| --- | --- | --- | --- | --- | --- |
| `hull` | FortressOuter | (7.0, 7.0) | (256,256) | — | root，linkedBodyPart=外环墙，armorMultiplier 1.6、deflectChance 0.2、damageMultiplier 0.6、collision+hitbox |
| `mg_turret_left` | Turret | (1.8, 1.8) | (256,333)（炮塔基座，终稿实测） | (116,232) | isTurret、aimAtTargetWeight 0.8、aimMaxAngle 75、muzzlePixel (256,35)、linkedBodyPart=炮塔（左） |
| `mg_turret_right` | Turret | (1.8, 1.8) | (256,333) | (396,232) | 同上（右） |
| `silo_nw/ne/sw/se` | SiloClosed | (1.5, 1.5) | (256,256) | (170,155)/(342,155)/(170,358)/(342,358) | linkedBodyPart=发射井、muzzlePixel (256,256)（弹从盖中心出） |
| `radar` | Radar | (1.2, 1.2) | (256,336)（桅杆底，终稿实测） | (256,80) | continuousSpinDegPerTick 0.4、纯装饰（无 linkedBodyPart 亦可，暂挂炮塔组外不加血量耦合——设计决定：**不挂 BodyPart**，避免打断雷达影响战斗） |

P1 partAttacks：
- 机枪（两炮塔各一）：kind=Ranged、projectileDef=`MMT_Bullet_FortressMG`、burstShotCount 8、ticksBetweenBurstShots 4、cooldownTime 2.2、warmupTime 0.5、range 28、左塔 sectorCenterDeg -90 / 右塔 +90、sectorHalfAngleDeg 100、accuracyShort 0.80/Medium 0.72/Long 0.60、attackAnim=`MMT_Fortress_Anim_MGFire`、soundCast=原版机枪音。
- 导弹（4 井各一）：kind=Ranged、projectileDef=`MMT_Bullet_FortressMissile`、burstShotCount 1、cooldownTime **15**、warmupTime 1.2、minRange 8、range 40、forcedMissRadius 2.5（区域轰炸感）、initialPhaseOffset01 各井错开 (0/0.25/0.5/0.75)、attackAnim=`MMT_Fortress_Anim_MissileLaunch`。

### P2 `MMT_FortressRig_P2`（5 节点）

| nodeId | 贴图 | drawSize | 说明 |
| --- | --- | --- | --- |
| `hull` | FortressMid（残环+井阵整盘） | (6.2, 6.2) | root，linkedBodyPart=外环墙（残）、armorMultiplier 1.2 |
| `silo_nw/ne/sw/se` | SiloOpen | (1.6, 1.6) | pivot (256,235)（井环中心实测）、socket 同 P1、muzzlePixel (255,220)（导弹鼻）；导弹 partAttack：cooldownTime **4**、burstShotCount 2、ticksBetweenBurstShots 10、其余同 P1 |

"齐射"实现注记（2026-12-07）：不用 weaponEmitters Salvo（其按 weaponDefName/verbTag 匹配调用来源，与 partAttacks 的绑定未验证），改为 **4 井同相位（initialPhaseOffset01=0）同 CD 自然齐发**，简单可靠。~~雷达骨保留~~ 终稿 FortressMid 贴图无雷达基座（雷达随外环一同被毁），P2 已移除雷达节点（2026-12-07 终稿校正）。

### P3 `MMT_FortressRig_P3`（7 节点）

| nodeId | 贴图 | drawSize | 说明 |
| --- | --- | --- | --- |
| `hull` | FortressCore | (4.0, 4.0) | root，linkedBodyPart=要塞核心、isReactorCoreBone、persistentVfxPreset=ReactorCoreGlow（青色）、damageMultiplier 1.2（外露更脆）、armorMultiplier 0.9 |
| `laser_emitter` ×6 | LaserEmitter | (1.2, 1.2) | pivot (256,287)（基座盘心实测）；绕核心六边形分布 socket（终稿实测）：(255,99)/(393,179)/(394,328)/(255,400)/(116,328)/(118,179)，baseAngle 各朝外（0/60/120/180/240/300），linkedBodyPart=激光发射器、muzzlePixel (256,82) |

P3 partAttacks（每门激光一）：kind=Ranged、projectileDef=`MMT_Bullet_FortressLaser`、burstShotCount 3、ticksBetweenBurstShots 6、cooldownTime 3、warmupTime 0.6、range 34、arcReference=BoneWorldAngle、sectorCenterDeg=各门朝向、sectorHalfAngleDeg 50、initialPhaseOffset01 六门错相、attackAnim=`MMT_Fortress_Anim_LaserFire`、vfxColor 青。

## 6. 护盾 Comp（P3 核心，新 C#）

`Source/MyModeTest/Quests/BossShield.cs`：`CompProperties_MMTBossShield` + `CompMMTBossShield` + Harmony prefix 补丁 `Pawn.PreApplyDamage`（PatchAll 自动注册）。**仅当宿主当前 rig 为 P3（核心暴露）时护盾生效**——判定方式：comp 内反射读 GCF 阶段状态代价高且引入软依赖，简化为 **CompProperties 配 `activeOnlyWhenCoreExposed=true` 时检查宿主身上是否存在 `MMT_FortressCore` 部位的可视暴露条件**；更直接的实现：护盾 comp 监听 `hediff` 或由阶段变形 comp 联动不可行（GCF 无此钩子）→ **最终决定：护盾全程存在于 comp，但只在 P3 阶段启用，启用检测 = 宿主 `CompGiantRig` 当前 rigDef == `MMT_FortressRig_P3`（反射读 GCF comp 的 CurrentRig 属性，GCF 缺席时 comp 根本不会加载到任何 pawn 上，因为引用它的 ThingDef 在 GCFBoss 条件文件夹里）**。

机制与默认数值（全部走 XML，C# 无硬编码视觉参数）：

| 字段 | 默认 | 说明 |
| --- | --- | --- |
| `maxShield` | 600 | 护盾值上限 |
| `regenDelayTicks` | 600 | 最后一次受击后 10s 才开始回充 |
| `regenPerSecond` | 60 | 回充速率 |
| `breakDownticks` | 900 | 护盾被打空后 15s 瘫痪期（期间不回充） |
| `activeRigDefName` | MMT_FortressRig_P3 | 仅该 rig 下护盾生效 |
| `shieldTexPath` / `shieldTint` | Things/Mote/MMT_FortressShieldRing / 青 (0.4,0.9,1,0.8) | 受击护盾环 mote |
| `absorbSoundDefName` / `breakSoundDefName` | 原版护盾/EMP 音 | 音效 |
| `absorbDamageDefs` | 空=全部吸收 | 可配白名单 |

行为：护盾值>0 → 伤害 absorbed=true（不扣部位血）、扣护盾值、放护盾环 mote；护盾打空 → 破碎（EMP fleck+音效）进入瘫痪；瘫痪结束且 regenDelay 满足后按速率回充至满。

## 7. 技能（stageAbilities，仅 P3 注入）

`MMT_Fortress_CoreBeam` 主光束（复用 `MyModeTest.CompProperties_MMTBeam`，纯 CD 路线同熔核巨像技能）：

效果设计卡：青色粗光柱自核心射向目标，宽 1.2 格（width）、射程 30（range）、持续 300 tick（5s 引导）、每 10 tick 6 点 Burn（igniteChance 0）、tint (0.4,0.9,1)、headVertical=false；cooldownTicksRange 1800。贴图复用 `Things/Mote/MMT_SkillBeam*` 现有素材染青，不新增贴图。aiCanUse=true、writeCombatLog。

## 8. 弹体（ThingDef ×3）

| defName | 用途 | 要点 |
| --- | --- | --- |
| `MMT_Bullet_FortressMG` | 机枪弹 | 高速小弹，10 Sharp，贴图复用原版 ChargeShot/Tracer 类占位 |
| `MMT_Bullet_FortressMissile` | 导弹 | 高爆（Bomb 伤害、爆炸半径 2.9、伤害 30）；自定义弹体类 `MyModeTest.Projectile_FortressMissile`（`Quests/FortressProjectiles.cs`）：出井先垂直上升 45 tick（弹体停井上方爬高+尾烟尾焰，上升参数走 `DefModExtension_FortressMissile`），再转高空巡航（flyOverhead 不可拦截、arcHeightFactor 1.0 抛物线弧高+地面投影），落点范围爆炸；自定义贴图 `GCFBoss/Textures/Things/Projectile/MMT_FortressMissile.png` |
| `MMT_Bullet_FortressLaser` | 激光束弹 | 14 Burn、AP 0.6；自定义弹体类 `MyModeTest.Projectile_FortressLaser`：伤害结算沿用 Bullet，绘制为「发射口→弹头」连续青色光束（宽度呼吸脉冲，参数走 `DefModExtension_FortressLaser`：beamTexPath/beamWidth/beamColor）+ LaserRay 弹芯，命中补电光闪 |

## 9. ThinkTree `MMT_GiantFortress`

优先级：Despawned/Downed/LordDuty → `JobGiver_AIAbilityFight`(CoreBeam) → `GiantCreatureFramework.JobGiver_GiantPartCombatPositioning`（驱动全部 partAttacks；位移锁死下纯站桩开火）→ WanderAnywhere（Deadly）。

## 10. 动画（GiantAnimDef ×7，全部非循环、无位移关键帧）

`MMT_Fortress_Anim_MGFire`（炮塔后坐：scaleY 微缩+offset 回弹，12 tick）/`_MissileLaunch`（井盖翻开角度+井体微震，40 tick）/`_LaserFire`（发射器充能发光缩放脉冲，20 tick）/`_MorphOut`/`_MorphIn`（整盘缩放+辉光脉冲，60 tick）/`_Downed`（轻微下沉，本 Boss  painImmune 几乎不触发，防御性配置）/`_Death`（殉爆坍塌：整盘 scale 缩+倾斜+暗化，90 tick）。

## 11. 贴图清单（占位先行，终稿按提示词文档覆盖）

目录 `GCFBoss/Textures/Things/Pawn/GiantFortress/`，全部 512×512 RGBA 俯视、部件朝 12 点、关节重叠区画足：

| 文件 | 用途 |
| --- | --- |
| FortressOuter.png | P1 整盘（完整环墙+闭合井+基座） |
| FortressMid.png | P2 整盘（外环残骸+暴露井阵） |
| FortressCore.png | P3 整盘（核心+激光基座环） |
| Turret.png | 机关枪炮塔（双联枪管，枢轴在基座） |
| SiloClosed.png / SiloOpen.png | 导弹井 闭/开 |
| LaserEmitter.png | 激光发射器 |
| Radar.png | 雷达桅杆（装饰旋转） |
| MMT_FortressShieldRing.png（放 `1.7/Textures/Things/Mote/`） | 护盾受击环 mote |

六槽色板（对齐概念图）：主色亮 `#6B7B8C` 钢灰蓝 / 中 `#46525E` / 暗 `#2A3138`；结构色 `#1E2429`；点缀色 `#35D6E8` 能量青 + `#E8862A` 警戒橙；最深色 `#14181C`（≥#3E4248 明度要求针对生物画风，机械画风按 GCF 手册画风 1 执行）。提示词文档 `docs/mmt-fortress-boss-texture-prompts.md`（GCF 绿幕规范+画风 1 工业矢量喷枪）。

## 12. 音效

全部复用原版：机枪=Shot_Minigun 类、导弹=火箭发射音、激光=Shot_ChargeBlaster、爆炸/EMP=原版爆炸音、死亡=机械蜈蚣殉爆音。不新增音频资产。

## 13. 文件清单

新增：
- `GCFBoss/Defs/Bodies/MMT_Bodies_Fortress.xml`
- `GCFBoss/Defs/GiantRigDefs/MMT_GiantRigs_Fortress.xml`
- `GCFBoss/Defs/GiantAnimDefs/MMT_GiantAnims_Fortress.xml`
- `GCFBoss/Defs/ThingDefs_Races/MMT_Races_Fortress.xml`（含弹体×3）
- `GCFBoss/Defs/AbilityDefs/MMT_Abilities_Fortress.xml`
- `GCFBoss/Defs/ThinkTreeDefs/MMT_ThinkTrees_Fortress.xml`
- `GCFBoss/Languages/ChineseSimplified/Keyed/MMT_GiantFortress_Keys.xml`
- `GCFBoss/Patches/MMT_Patches_Fortress.xml`
- `GCFBoss/Textures/Things/Pawn/GiantFortress/*.png`（占位）+ `1.7/Textures/Things/Mote/MMT_FortressShieldRing.png`
- `Source/MyModeTest/Quests/BossShield.cs`
- `tools/validate/giantfortress.py`
- `docs/mmt-fortress-boss-texture-prompts.md`

修改：`AGENTS.md`（GCFBoss 条目+源文件一览）。

## 14. 校验与验收

- `tools/validate/giantfortress.py`（仿 giantfireboss.py）：文件齐全、3 rig/7 动画/技能/弹体/Keyed/补丁引用闭环、节点像素 0~512、贴图存在、阶段 comp 3 stages、护盾 XML 字段与 C# 类一致；注册进 `validate_new.py` 自动发现。
- `dotnet build` 通过；`validate_new.py all` 全绿。
- 游戏内验收：P1 机枪扫射+偶发导弹 → 转 P2 导弹齐射 → 转 P3 多方位激光+主光束+护盾吸收/破碎/回充 → 终爆击杀。

## 15. 风险与待定

1. ~~零移速部位攻击~~（已定案 2026-12-07；2026-12-08 修订）：MoveSpeed=0 + 原地转向；「真正的不动」由 `DefModExtension_MMTImmobile` 补丁锁死（0 移速在 1.7 仍是 450 tick/格慢爬，且不能免疫击退），非建筑化（GCF 全框架耦合 Pawn，见 §1 形态说明）。
2. 护盾生效判定依赖反射读 GCF `CompGiantRig` 当前 rigDef 名；若 GCF 内部字段名与预期不符，实施时按 GCF 源码（只读克隆 `GiantCreatureFramework/Source/`）校正。
3. pivot/socket 像素为占位图标定值，终稿贴图后必须复核（熔核巨像同流程）。
