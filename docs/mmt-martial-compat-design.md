# MMT × IOK（Martial Arts Unlimited）兼容整合设计

2026-12-22 定稿。目标 Mod：**MANA ODYSSEY: MARTIAL ARTS UNLIMITED™**（packageId `hito.isekaioverkill`，下称 IOK），MO 的武术扩展，自身硬依赖 MO。整合方式整体镜像 MO 的处理（硬依赖 + 桥补丁 + 凭证门禁 + 天赋树解锁），本文档记录 IOK 机制面（反编译 `IsekaiOverkill.dll` v0.22 所得）与 MMT 的挂接点。

## 一、IOK 机制面（反编译事实）

### 1.1 淬体 Body Comp

- `IsekaiOverkill.Arts.Body : ThingComp`，`OverkillMod` 静态构造时给**全部 Humanlike race** 追加（含敌对派系与 MMT 克隆 humanlike）。
- `public float Practice`：淬体进度（小时数）；`Stage` = `ManaOdyssey.CoreStage.At(Practice)` 纯函数派生（MO 的 18 阶表，`HoursFor(n)=9×1.22^n` 累计，`HoursTo(stage)` 为阶段起始小时数）。
- **唯一增长入口** `Body.Temper(float hours, bool combat)`：训练（JobDriver_Temper/Form）、对练（JobDriver_Spar）、战斗招式命中全走它。体内自带封顶：
  `cap = MartialTuning.StageCapFor(pawn)`（默认实现 = MO `CompManaCore.StageCapFor`，即全局威胁封顶设置；IOK 设置里 FollowThreat 关闭时另有开关），`Practice` 钳在 `HoursTo(cap+1)-0.01`。
- 跨段时 `PayStages(oldStage, newStage)` 发洞察，并发「 reached xx 段」通告（仅玩家派系）。

### 1.2 洞察（insight）货币

| 方向 | 成员 | 说明 |
|---|---|---|
| 字段 | `private int insight`（scribe `okInsight`） | 余额 |
| 获取 | `private void Award(long n)` | **唯一获取出口**：PayStages（升段）、Earn（训练课时/战斗 HitsPerPoint 次招式=1 点）、DevInsight 全走它 |
| 显示 | `public int Points` getter | Body 页签/锻造窗口全部读它 |
| 消耗 | `Unlock(School,int)` / `Learn(Art)` / `Boost(Art,int)` / `Create(Form,int)` | 均为 public，体内直接 `insight -= cost`（含 `insight >= cost` 检查） |
| 初始化 | `MigrateLessons()` 内 `insight = CompManaCore.StartingPoints` + 旧档扣除 LearnCost | 直写字段不经 Award；调用点为 PostExpose 清理方法（`!currentLessons` 旧档迁移时） |

### 1.3 UI 接线

- 武术学校 / 连段锻造（ForgeWindow）/ 身体属性页全部经由 `BodyTab`（Harmony patch `ITab_ManaCore`）挂在 **MO 的 Mana 页签**里——IOK 自身没有独立页签。
- 出招指令走 `Body.CompGetGizmosExtra()`（MartialCommands），不依赖页签。

### 1.4 与 MMT 既有补丁的冲突面

- **实际阻断**：MMT `ManaColonistRng.ItabVisiblePostfix` 对未觉醒亲和的殖民者隐藏 MO Mana 页签 → 武术 UI 整体不可见（出招 gizmo 仍在，但无法学习/编连段）。
- IOK 的 `Pawn.PreApplyDamage`（优先级 800/799/400/0，招架/连击结算）、`TryStartAttack`、`TryCastNextBurstShot` 等补丁与 MMT 护盾吸收（EliteShield/BossShield）机制正交，共存无需处理。

## 二、整合设计（镜像 MO 处理）

### 2.1 硬依赖

- `About/About.xml`：modDependency `hito.isekaioverkill` + loadAfter（列于 `JellyCreative.AManaOdyssey` 后）。
- `MyModeTest.csproj`：`IsekaiOverkillModPath`（env `ISEKAIOVERKILL_MOD_PATH` 覆盖，默认 `D:\steamcmd\steamapps\workshop\content\294100\3855918334`），编译期引用 `Assemblies\IsekaiOverkill.dll`（Private=false，仅编译期）+ ValidateRimWorldPath 缺失报错。

### 2.2 桥文件（Source/MyModeTest/Patches/，命名/结构镜像 MO 桥；public 类型直接 typeof，internal/private 走 AccessTools，探测失败只记日志；一切分流只作用玩家派系，NPC 原样）

**MartialBridge.cs**（探测总入口 + 共用 API + 练武 XP 钩子）：
- `TryPatch(harmony)`：探测 `Body` 的 `Temper`/`Practice` 字段等，挂练武 XP 钩子。
- `HasMartialAwakening(Pawn)`：查 hediff `MMT_Talent_G_Martial`（Isekai 星座 `G_Martial` 节点解锁时发放的觉醒标记，含近战命中 +1）。
- `MartialStageCap(Pawn)`：读 `CompPawnProgress.martialStageCap`（新增 int 字段，默认 0，scribe 存档）。
- `TryMartialBreakthrough(Pawn, out fail)`：cap<17 时 `martialStageCap++`（IOK 的 Temper 封顶随之放行，无需直写 Practice）。
- XP 钩子：`Body.Temper` postfix → `CompPawnProgress.AddXp`（combat 每次招式 +1，训练每小时 +4；对标冥想 8/次、施法 15+10×tier）。仅玩家派系。
- 体力条门禁：`Body.CompGetGizmosExtra` postfix 剔除 `IsekaiOverkill.Arts.StaminaGizmo`——IOK 原生对玩家殖民者无条件吐体力条 gizmo，未武术觉醒（无 `MMT_Talent_G_Martial`）时过滤，觉醒后恢复，NPC 原样。

**MartialPointsBridge.cs**（洞察并入历练池，镜像 ManaPointsBridge 四件套）：
- 获取清零：`Award` postfix → 字段减回 n，`comp.talentPoints += n`；
- 显示走池：`Points` getter postfix → 返回 `comp.talentPoints`；
- 扣除物化：`Unlock`/`Learn`/`Boost`/`Create` prefix 把 `insight` 填成池值、postfix 余额写回池并清零（`suppressSweep` 防物化期间 Award/PayStages 重入）；
- 初始化 sweep：`MigrateLessons` postfix → 字段余额并入池清零（覆盖 StartingPoints 直写与旧档扣除后的余额）。

**MartialStageGate.cs**（体术阶段门禁，镜像 ManaStageGate）：
- patch `IsekaiOverkill.Arts.MartialTuning.StageCapFor(Pawn)`（internal static，经 `typeof(Body).Assembly.GetType` 取）prefix：玩家殖民者返回 `MartialBridge.MartialStageCap(pawn)`（默认 0），NPC 放行原逻辑。
- IOK 原生 Temper 封顶（`HoursTo(cap+1)-0.01`）自动完成钳顶，**MMT 不需要自己钳 Practice**；满 17 阶后 IOK 自身 return。
- 突破入口：复用亲和调谐凭证（MMT_ClassToken）第三用途「体术突破」——扩展 `CompManaBreakthrough`：条件=玩家殖民者 + 已武术觉醒 + cap<17 + Practice 已顶到当前 cap 上限；结算调 `TryMartialBreakthrough`。gizmo「体术突破」与「魔核突破」并列（Pawn.GetGizmos postfix 同一挂点），凭证右键 FloatMenu 同理。**2026-12-22 修订：不再原地直结，与 MO 魔核突破完全同规格走魔法阵仪式**——新增 `ManaRitualKind.MartialBreakthrough = 2`，`FindBestCircle` 按 `martialStageCap + 1` 作为目标阶校验 `CheckStructureReqs` 构件，时长复用 `breakthroughTicks`，仪式结束 `PerformRitual` 调 `DoMartialBreakthrough`（背包有 `MMT_ClassToken` 才突破并扣 1 张），gizmo 不可用法阵时 Disable 显示原因。**2026-12-23 三档凭证修订**：凭证拆为初级（`MMT_ClassToken` 改名「初级凭证」）/高级（`MMT_ClassTokenAdvanced`）/传奇（`MMT_ClassTokenLegendary`），规则集中在 `ManaTokenTiers.cs`——MO 与武术额外槽第 1/2/3 次扩槽分别扣初/高/传奇；魔核与体术突破按当前阶/当前 cap 0~5、6~11、12~16 分别扣初/高/传奇。掉落规则 2026-12-23 二次修订为概率独立掷点（碎片 50%×1~2 个、成品 40%×1 张）：初级碎片全阶段掉、成品 ≥B 掉（F~C 只掉碎片）；高级碎片 B 起掉、成品 S 起掉；传奇碎片 S 起掉、成品 SSS 起掉。三档各有独立碎片（初级/高级/传奇凭证碎片），各自 3 合 1 在装备强化台合成对应成品。Boss 掉落同步随机化（世界 Boss 与军械库奖励固定 N≥2 改 1~N、固定 1 改 0~1，Boss 巢穴库房同步放开）。校验 `token_tiers`。

### 2.3 页签放行（ManaColonistRng.ItabVisiblePostfix 改条件）

`AttunedCount(pawn) > 0 || MartialBridge.HasMartialAwakening(pawn)`——武术觉醒者（即便非法师）也能看到 MO Mana 页签，从中进 Body 页；未觉醒者照旧隐藏。

### 2.4 天赋树「武术觉醒」叶子

- **2026-12-22 起（取代旧通用树 G_FR3 挂法）**：（历史位置记录：原注入 Isekai 决斗家星座 `DL_CP_PerfectCounter` 外侧 2.0 格处，现已取消，）原独立节点由 `MMT_Patch_IsekaiConstellation.xml` 注入，现已从补丁与生成器移除。
- **独立「武术觉醒」节点 `G_Martial` 已移除（2026-12-22 二轮修订）**：星座注入补丁只注入 17 个 MO 亲和觉醒节点；改为 `IsekaiConstellationBridge` 在任一 MO 亲和节点 `GrantAffinity` 成功后同步发放 `MMT_Talent_G_Martial` hediff（解锁武术界面与体力条），**不另收节点费与亲和调谐凭证**。新增 `CompPawnProgress.mmtGrantedMartial`（scribe 字段）标记本桥附带授予的武术：当 MO 特殊节点被洗光（`!AnyMoSpecialUnlocked`）时调 `RevokeMartialAwakening` 一并回退，老存档既有武术（`mmtGrantedMartial=false`）不受影响。旧档/热替换前残留的 `G_Martial` 已解锁记录由 `ScrubRemovedMartialNode` 在同步与 `BeginRespecOrResetOp` 前清理。未觉醒时不显示体力条；`IsekaiConstellationBridge` 在解锁成功时发放 hediff `MMT_Talent_G_Martial`（`MMT_Hediffs_Talents.xml` 保留，内含近战命中 +1 与觉醒标记），旧档已觉醒者经 `constellationUnlocks` 账本直接登记解锁。
- 解锁与洗点回退：`IsekaiConstellationBridge` 的 `PassiveTreeTracker.Unlock` Prefix 拦截特殊节点，完成门禁与扣点后 `pawn.health.AddHediff` 发放标记 hediff，并记入 `constellationUnlocks` 账本；洗点（Isekai `Respec`/`FullRespec`/`ResetToFresh`）洗掉该节点时退还节点 cost，并由 `MartialBridge.RevokeMartialAwakening` 移除标记 hediff、调 IOK 原生 `Respec(seal)` 洗掉已开学派与招式（返还洞察经 `MartialPointsBridge` 并入统一池；Practice 与已突破 `martialStageCap` 保留）。MO 亲和节点同理调 `ManaOdysseyBridge.RevokeNodeAffinity` 移除该系调和，满足条件时回退节点授予的法师身份。
- 重跑 `python tools/build_mmt_talent_trees.py` 落盘生成物，`--check` 幂等。

## 三、玩家流程（设计意图）

1. 任意殖民者天生带 Body（IOK 原生），训练/战斗可累积 Practice 与洞察——但洞察即时并入历练池，武术 UI 不可见，体术封顶 0 阶。
2. 在 Isekai 星座盘点亮任意一个 MO 亲和觉醒节点（原节点 cost，无需额外凭证）→ 同时获得武术觉醒：Mana 页签与体力条放行，Body 页可用，可用历练池点数学门派/招式/编连段。
3. Practice 顶到当前 cap 上限后停涨 → 用亲和调谐凭证「体术突破」→ cap+1 继续修炼，直至 17 阶。

## 四、校验与文档

- 套件 `tools/validate/martial.py`（`SUITES = {"martial": ...}`）：About.xml 依赖项、星座注入补丁含 17 个 MO 亲和节点且不含独立 `G_Martial`、标记 hediff 存在、MO 亲和解锁同步发放武术与 `mmtGrantedMartial` 洗点回退接线、体力条门禁与生成器 `--check` 幂等。
- AGENTS.md 同步：IOK 硬依赖条目、Patches/ 三个桥文件、校验名单。

## 五、数值锚点（可调）

| 项 | 值 | 说明 |
|---|---|---|
| 战斗 XP | +1/次成功招式 | Temper(combat=true) 调用即一记 |
| 训练 XP | +4/小时 | Temper(combat=false) 按 hours 计 |
| 武术觉醒 cost | 3 历练点 | 对标亲和叶 cost 2、位置更深 |
| 初始体术 cap | 0 阶 | 与 MO 法师觉醒后 0 阶起步一致 |
