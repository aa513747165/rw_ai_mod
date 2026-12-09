# GCF（Giant Creature Framework）BOSS 制作指南

> 手工分析文档（非生成物）。基于本地只读克隆 `GiantCreatureFramework/`（GitHub: sanguodxj-byte/GiantCreatureFramework，MIT 许可）。
> 目标读者：MMT 制作组成员。回答两个问题：**如何用 GCF 做 BOSS**、**做之前要准备什么材料**。

## 1. GCF 是什么

GCF 是 RimWorld 1.7 的巨兽框架（依赖 Harmony，全 DLC 可选）。原版大型生物只是"一张平移的贴图"；GCF 在其上加了**骨骼拼装 + 蒙皮动画 + 多格模拟**层：

| 能力 | 对 BOSS 的意义 |
| --- | --- |
| 多部件骨骼动画（头/颈/肢/翼/尾/炮塔独立运动，贝塞尔链/软鞭/2D 蒙皮） | BOSS 不再是一张图，而是会走会转身会挥爪的活物 |
| 断肢战损（打掉尾巴=封掉远程弹幕，打掉腿=减速，断口掉残骸+伤痕贴图） | 部位破坏玩法，经典怪猎式 BOSS |
| 三层多格脚印（核心碰撞格/视觉冠层/受击轮廓格，实时旋转光栅化） | BOSS 占十几格，小人可在任意部位格上近战/治疗，不会"穿模" |
| 多炮口齐射、360° 炮塔、部位武器 `partAttacks`（近战/远程/弹射） | 多武器同时开火、每个肢体独立攻击节奏 |
| **多阶段变形** `CompProperties_GiantPhaseTransform` | 血量阈值触发 P1→P2→P3 换骨架/换技能/换外观 |
| 飞行/水栖/载具运动、高空入场动画、世界地图旅行 | BOSS 从天而降入场、世界 Boss 跨图远征 |
| 顶部 Boss 血条 `GiantHealthBarDef` | 自带屏幕顶部血条样式（MMT 整合时已屏蔽，见 §6） |

内置完整范例 **重型机械蝎 `GCF_MechScorpion`**：18 骨骼（甲壳+8腿+2钳+7节尾）、10 个动画、部位武器（钳近战+尾针等离子弹幕）、断肢瘫痪，是做 BOSS 的最佳模板。

## 2. 两条制作路线

### 路线 A：静态 XML（推荐给 MMT）

和我们现有链一样的纯 Def 开发模式，把 BOSS 做成 GCF 的加载模组（或 MMT 内 Def + GCF 依赖）：

1. 准备部件贴图（见 §4 规格）放入 `Textures/`。
2. 写 `BodyDef`（解剖树，决定哪里能被打断）。
3. 写 `GiantRigDef`（骨架：`nodes` 拼装 + 动画引用 + 空间层 + 武器/发射口）。
4. 写 `GiantAnimDef` ×N（待机/行走/转身/每个攻击动作/倒地/死亡，关键帧动画）。
5. 写 `ThingDef`（挂 `CompProperties_GiantRig`，`race.renderTree=GCF_GiantSkeletalRenderTree`）+ `PawnKindDef`。
6. 可选：`GiantCreatureDef`（入场动画）、`CompProperties_GiantPhaseTransform`（多阶段）、`ThinkTreeDef`（AI）。
7. 开发模式用骨骼/碰撞格叠层与 `Dialog_GiantRigInspector` 检查，进游戏实测。

### 路线 B：游戏内"巨兽工坊"AI 终端（GCF 自带，可选）

Mod 设置开启后，游戏内终端提供 `generate_image`（文生图出绿幕部件图）→ `extract_sheet`（抠图切件）→ `warp_bone`（变换到 512 画布）→ `generate_locomotion_anim`（按预设自动生成步态关键帧）→ `validate_creature`（校验+拼装预览）→ `inject_creature`（热注入不重启）→ `spawn_creature` 全流程。**需要用户自备 LLM 和文生图 API key**。适合快速原型，量产 BOSS 仍建议走路线 A 落入版本库。

## 3. 一个 BOSS 的最小文件清单（以机械蝎为模板）

| 文件 | 内容 | 机械蝎实例 |
| --- | --- | --- |
| `Bodies_<Boss>.xml` | 1 个 `BodyDef`（~18 个 BodyPartDef，核心件标记致命） | `GCF_Body_MechScorpion` |
| `GiantRigDefs_<Boss>.xml` | 1 个 `GiantRigDef`：18 个 `BoneNodeDef` + bezierChains + steering + weaponEmitters + partAttacks | `GCF_Rig_MechScorpion` |
| `GiantAnimDefs_<Boss>.xml` | 每个引用到的动画一个 `GiantAnimDef`（行走/转身左右/每个近战/远程/倒地/死亡 ≈ 10 个） | 50KB 关键帧 |
| `Races_<Boss>.xml` | `ThingDef`（comps 挂 GiantRig）+ `PawnKindDef` + 弹体 ThingDef | `GCF_MechScorpion` |
| `GiantCreatureDefs_<Boss>.xml`（可选） | 入场动画、防跨墙锁定 | `GCF_Creature_MechScorpion` |
| 贴图 | 每个骨骼 1 张 512×512 RGBA PNG（机械蝎 18 张） | `Textures/Things/Pawn/GiantCreature/MechScorpion/` |

多阶段 BOSS 每阶段一套 `GiantRigDef`（可复用贴图/动画），由 `CompProperties_GiantPhaseTransform.stages` 串联：血量阈值触发，支持变形动画、换技能组（`stageAbilities`）、体型/血量/护甲/移速修正、转阶段爆炸与 EMP、最终阶段自毁（`finalMeltdownRadius/Damage`）。

## 4. 贴图硬性规格（与 MMT 现有贴图工作流差异最大之处）

- **每张部件 512×512 RGBA PNG，俯视 90° 正交，部件统一朝 12 点方向**（不是 MMT 建筑的四朝向贴图；GCF 靠骨骼旋转表达朝向，只需 eastVariant/westVariant 可选侧向变体）。
- 每个 `BoneNodeDef` 需标定：`pivotPixel`（自身旋转中心，左上角原点像素坐标）与 `parentSocketPixel`（在父部件贴图上的连接点）——**关节连接处要画足不透明重叠区，否则动起来露缝**。
- **人形/直立造型 Boss 的四肢必须外展构图**（2026-12-09 熔核巨像 v1 教训）：纯俯视下"贴着躯干垂下去"的手臂和腿投影全落入躯干剪影内，游戏里等于不显示。四肢贴图要按"外展撑地"姿态绘制（拳/足落在躯干轮廓外，参考机械蝎八腿外展），外展角用 rig `baseAngle` 表达、贴图本体沿竖直轴绘制。反例与改法见 `docs/mmt-giant-fireboss-texture-prompts.md` v2。
- AI 出图走 GCF 的绿幕流程：纯 `#00FF00` 背景、部件间留宽间距、前景色满足 `G-max(R,B)<=20` 不被抠掉；机械用"画风1 工业矢量喷枪"、生物用"画风2 厚涂"，提示词模板在 `1.7/AgentSkills/manuals/sprite_prompts_and_matting.md`。
- 骨架装配尺寸用 `drawSize`（地图格），动画时间用 Tick（60=1秒）。

## 5. 你需要提供的材料清单（BOSS 委托制作时按此给）

**必需：**

1. **概念设定**：BOSS 名字、形态（兽/机械/混合）、主题、体型（体宽格数，参考机械蝎 drawSize 3.6 格）、一句话战斗风格（近身碾压/远程弹幕/召唤/变形）。
2. **美术风格指定**：画风1（机械矢量）或画风2（生物厚涂）；六槽色板（主色亮/中/暗、结构色、点缀色、最深色明度≥#3E4248 级别）；或直接给参考描述让我写 AI 提示词文档（按 MMT 惯例先占位图+提示词文档，后出终稿覆盖）。
3. **部件切分方案**：哪些部件独立可动/可破坏（如：躯干、头、左臂、右臂、尾×N、翼×2、炮塔×N）。不确定可只给形态描述，我按机械蝎拓扑出方案再确认。
4. **动作清单**：至少 待机/行走/转身/死亡 + 每个攻击动作各一（每个攻击动作 = 一个非循环 `GiantAnimDef` + 关键帧设计或走 `generate_locomotion_anim` 预设草案）。
5. **武器与数值**：每个攻击部位的 伤害类型/伤害值/穿甲/射程/扇形角/前摇/冷却/连发数（对应 `GiantPartAttackDef` 字段）；弹体外观（可复用原版弹体贴图）。
6. **阶段设计**（多阶段 BOSS）：几个阶段、每阶段触发血量、外观差异（换 rig 还是换辉光色）、各阶段技能/数值差异、转阶段特效（爆炸/EMP）、最终自毁与否。

**可选：**

7. **特殊机制**：断肢惩罚（断尾封远程等）、疾奔冲撞、建筑破拆、飞行阶段、水栖、召唤舰载机（机库 comp）、入场动画（天降/空投舱）。
8. **音效**：受击/死亡/吼叫可先用原版机械蜈蚣音效占位（机械蝎就是这么做的）。
9. **阴影/辉光贴图**：不配则框架用默认投影。
10. **对接诉求**：是否挂进 MMT 现有系统（`BossPool`/`WorldBoss`/`Dungeon` 副本），还是独立 GCF 模组。

## 6. 与 MMT 的整合建议

- GCF 是独立 Mod（packageId `sanguo.giantcreatureframework`），MIT 许可。推荐**外部依赖**模式：玩家同时装 GCF + MMT，About.xml 声明 loadAfter；MMT 侧零编译依赖（沿用 MO 软兼容桥思路），BOSS 的 PawnKindDef 由 GCF 模组或独立 `[GCF]` 子模组提供，MMT 的 BossPool/WorldBoss 通过 defName 引用生成。
- 若要把 BOSS Def 直接收进 MMT 仓库，注意 GCF  dll 必须随 GCF 模组存在（我们不复制其程序集，版权上 MIT 允许但维护上不建议 vendoring）。
- **血条二选一已定案（2026-12-07）**：游戏内只显示 MMT BossHud。GCF 自带顶部血条无关闭开关（`healthBarDef` 留空也会经 `ResolveStyleDef` 回退默认样式），故 MMT 经反射补丁 `GiantBossHealthBarHUD.ShouldDisplayBossHealthBar` 恒 false 屏蔽之（`Source/MyModeTest/Patches/GcfBossBarSuppression.cs`，GCF 缺席静默，竞技场军队聚合条不受影响）；GCFBoss 各 rig 里的 `healthBarDef`/`healthBarTitleOverride` 字段随之失效，留着无害。MMT BossHud（`Source/MyModeTest/Quests/BossHud.cs`）已移植 GCF 血条视觉：装甲框体+刻度凹槽+标题牌匾、滞后血条、进场展开/退场收起动画、可展开部位树抽屉（通用化为原版解剖树，断肢置灰，不依赖 CompGiantRig）、点击选中跳镜头，并保留 MMT 段位徽章/词缀图标/世界 Boss 阶段徽记/HP 数值。GCF 血条为纯代码绘制，无贴图资产可复制。GCF 巨兽血量读 `SummaryHealthPercent` 即同步值（GCF 自身补丁），GCF Boss combatPower≥150 走 MMT BossHud 回退识别自动上条。
- EDL 难度位阶对接：GCF BOSS 的 combatPower、healthScaleFactor 可按 `MMT_ProgressionTiers.xml` 位阶表查表缩放。

## 7. 本地参考资料索引

| 路径 | 内容 |
| --- | --- |
| `GiantCreatureFramework/Docs/GiantCreatureFramework_Manual.md` | 总手册（视觉制作 1-9 节+能力导航） |
| `GiantCreatureFramework/1.7/AgentSkills/manuals/framework_capabilities_and_fields.md` | 77KB 完整字段表（座舱/阶段/武器/运动/机库/碰撞，含 C# 默认值） |
| `GiantCreatureFramework/1.7/AgentSkills/manuals/rig_body_and_anim_xml.md` | 骨架/动画/渲染字段速查 |
| `GiantCreatureFramework/1.7/AgentSkills/manuals/sprite_prompts_and_matting.md` | AI 出图提示词模板与抠图工具参数 |
| `GiantCreatureFramework/1.7/AgentSkills/manuals/workflow_and_taxonomy.md` | 工坊工作区结构与工具调用 |
| `GiantCreatureFramework/1.7/Defs/` | 机械蝎全套范例 Def（骨架/动画/身体/种族/血条） |
| `GiantCreatureFramework/Docs/CompGiantRig_Architecture.md` | CompGiantRig 源码职责导航 |
