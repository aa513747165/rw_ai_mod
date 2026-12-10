# 精英支援小队设计（医疗兵/盾牌兵/自爆兵/增益兵）

四种敌对精英支援单位，出现机制与精英爆破手（`EliteBreacher.cs`）同款：袭击注入管线
（`Patch_EliteSupportRaidInjection` 挂 `PawnGroupMakerUtility.GeneratePawns`），
不登记 PawnGroupMaker、按 combatPower 预扣袭击点数（保留 200 点下限）、
NegativeEvent 侦察播报。开关 `eliteSupportEnabled`。

## 出现门槛

**历练位阶 ≥ A（`ProgressionProfile.TierOf` tierIndex ≥ 5，EDL 10 天移动平均段位）且殖民地财富 > 50 万**
（`EliteSupportUtil.InjectionGateOpen`，精英爆破手 2026-12-10 起共用同一门槛判定，普通爆墙炸弹携带者配发曲线不受影响）。

满足门槛后数量按财富爬升：每类 1 名起步，每 +75 万 +1，每类封顶 2，四类合计 ≤5
（超出按 增益 > 医疗 > 盾牌 > 自爆 裁剪，预算不足从队尾裁）。

## 单位与技能数值

| 单位 | combatPower | 技能 | 数值 | 范围 | CD |
|---|---|---|---|---|---|
| 精英医疗兵 | 160 | 战地急救（单体，读条 1.2s） | 治疗池 30 | 射程 12 | 600t（10s） |
| | | 群体恢复（读条 2s） | 治疗池 14/人 | 射程 15 / 半径 4 | 1800t（30s） |
| 精英盾牌兵 | 200 | 个人护盾（常驻 hediff） | 300，受击停充 8s 后 25/s 回充，破碎瘫 6s | 自身 | 被动 |
| | | 群体护盾投射（读条 1.5s） | 150/人，限时 20s，不回充 | 射程 15 / 半径 5 | 2700t（45s） |
| | | 定点护盾力场（读条 1s） | 3 格能量墙 ×500HP，存在 15s，同派系场上最多 1 面 | 射程 20 | 3600t（60s） |
| 精英自爆兵 | 120 | 折跃突进（仅目标 >8 格才用） | Blink 瞬移 | 射程 14 | 480t（8s） |
| | | 引爆（1s 红圈警示） | Bomb 55 / 穿甲 30% | 触发半径 2.5 / 爆半径 3.5 | 一次性 |
| | | 死亡引爆（无警示半伤） | Bomb 27.5 | 半径 3.5 | 一次性 |
| 精英增益兵 | 150 | 战旗光环（被动，离开 3s 消退） | 移速 +10%、承伤 ×0.88 | 半径 9 | 被动 |
| | | 冲锋号令（读条 1s，限时 12s） | 移速 +35%、瞄准 ×0.75、承伤 ×0.8 | 半径 9（自身中心，≥3 友军才放） | 3000t（50s） |

爆炸结算走自写循环（`Thing_MMTDetonationTimer`）：伤 pawn 与全部建筑（含玩家建筑）、
豁免同派系 pawn；主动引爆到点时先摘死亡触发 Hediff 再击杀自爆兵（防双爆）。
号令期间光环对该友军退让（`HediffComp_WarcryAura` 摘除光环 buff），两层增益不叠加。

## AI 施法（ThinkTree 注入）

原版 Humanlike 思考树没有 AI 施法节点，故经 XPath（`MMT_Patch_EliteSupportThinkTree.xml`）
向根节点首位 Prepend 每技能一个分支：原版 `ThinkNode_ConditionalHasAbility` 门控 +
`ThinkNode_ConditionalHashIntervalTick` 30t 节流 + `JobGiver_MMTEliteAbility`（模式走 XML）：

- `HealAlly`：选扫描圈（25 格）内伤势总量最重（≥4）的同派系友军，射程外 Goto 贴近；
- `HealCluster`：选半径内受伤友军最密集的落点（≥2 伤员才放）；
- `BuffCluster`：群体护盾选友军最密集落点（≥3 人）；冲锋号令自身中心 ≥3 友军才放；
- `WallAtEnemy`：朝最近玩家炮塔（无则最近玩家建筑）前置 4 格展开力场；
- `BlinkToEnemy`：目标（优先建筑，其次 pawn）距离 >8 且 ≤14 时折跃贴脸；
- `DetonateSelf`：2.5 格内有玩家 pawn/建筑即引爆。

冷却中/无目标返回 null 落回原战斗逻辑；节点首位但守卫齐全（倒地/崩溃/非敌对派系跳过）。

## 克制关系

- 医疗兵：低输出站位靠后 → 优先狙杀奖励高；
- 盾牌兵：力场/护盾吃爆发 → 集火 500HP 墙或等 20s 护盾过期；
- 自爆兵：1s 警示圈是反应窗口 → 远程点杀只受半伤，击退/风筝可解；
- 增益兵：光环半径 9 → 分割队形或优先点杀。

## 文件清单

- C#：`Raid/EliteSupport.cs`（注入器+门槛）、`Raid/EliteSupportAI.cs`（施法 JobGiver）、
  `Raid/EliteShield.cs`（护盾/自爆 HediffComp + 吸收补丁）、`Raid/EliteSupportFX.cs`（力场/引爆物/光环）
- XML：`PawnKindDefs/MMT_PawnKinds_EliteSupport.xml`、`AbilityDefs/MMT_Abilities_EliteSupport.xml`、
  `HediffDefs/MMT_Hediffs_EliteSupport.xml`、`ThingDefs_Buildings/MMT_Buildings_EliteShieldWall.xml`、
  `ThingDefs_Misc/MMT_EliteSupport.xml`、`Patches/MMT_Patch_EliteSupportThinkTree.xml`
- 贴图：`Textures/Things/Building/MMT_EliteShieldWall.png`（占位，提示词 `docs/mmt-elite-support-texture-prompts.md`）
- 校验：`tools/validate/elitesupport.py`
