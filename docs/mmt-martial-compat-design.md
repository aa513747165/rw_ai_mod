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
- `HasMartialAwakening(Pawn)`：查节点 hediff `MMT_Talent_G_Martial`（生成器自 G_Martial 节点 effects 产出的节点被动，兼作觉醒标记）。
- `MartialStageCap(Pawn)`：读 `CompPawnProgress.martialStageCap`（新增 int 字段，默认 0，scribe 存档）。
- `TryMartialBreakthrough(Pawn, out fail)`：cap<17 时 `martialStageCap++`（IOK 的 Temper 封顶随之放行，无需直写 Practice）。
- XP 钩子：`Body.Temper` postfix → `CompPawnProgress.AddXp`（combat 每次招式 +1，训练每小时 +4；对标冥想 8/次、施法 15+10×tier）。仅玩家派系。

**MartialPointsBridge.cs**（洞察并入历练池，镜像 ManaPointsBridge 四件套）：
- 获取清零：`Award` postfix → 字段减回 n，`comp.talentPoints += n`；
- 显示走池：`Points` getter postfix → 返回 `comp.talentPoints`；
- 扣除物化：`Unlock`/`Learn`/`Boost`/`Create` prefix 把 `insight` 填成池值、postfix 余额写回池并清零（`suppressSweep` 防物化期间 Award/PayStages 重入）；
- 初始化 sweep：`MigrateLessons` postfix → 字段余额并入池清零（覆盖 StartingPoints 直写与旧档扣除后的余额）。

**MartialStageGate.cs**（体术阶段门禁，镜像 ManaStageGate）：
- patch `IsekaiOverkill.Arts.MartialTuning.StageCapFor(Pawn)`（internal static，经 `typeof(Body).Assembly.GetType` 取）prefix：玩家殖民者返回 `MartialBridge.MartialStageCap(pawn)`（默认 0），NPC 放行原逻辑。
- IOK 原生 Temper 封顶（`HoursTo(cap+1)-0.01`）自动完成钳顶，**MMT 不需要自己钳 Practice**；满 17 阶后 IOK 自身 return。
- 突破入口：复用亲和调谐凭证（MMT_ClassToken）第三用途「体术突破」——扩展 `CompManaBreakthrough`：条件=玩家殖民者 + 已武术觉醒 + cap<17 + Practice 已顶到当前 cap 上限；结算调 `TryMartialBreakthrough`。gizmo「体术突破」与「魔核突破」并列（Pawn.GetGizmos postfix 同一挂点），凭证右键 FloatMenu 同理。

### 2.3 页签放行（ManaColonistRng.ItabVisiblePostfix 改条件）

`AttunedCount(pawn) > 0 || MartialBridge.HasMartialAwakening(pawn)`——武术觉醒者（即便非法师）也能看到 MO Mana 页签，从中进 Body 页；未觉醒者照旧隐藏。

### 2.4 天赋树「武术觉醒」叶子

- 通用历练树（`tools/data/mmt_talent_tree_mapping.json` generalTree）**不开独立支路**：叶子挂既有深度 6 节点 **G_FR3「烈焰淬体」**（火焰支路，主题契合淬体）之下，深度 7 与 17 个亲和叶同级（用户确认：树只需保证最短路径 ≥6，允许交叉相邻）。
- 节点 `G_Martial`：nodeType Notable，cost 3，effects 近战命中 +1（生成器据此产出节点 hediff `MMT_Talent_G_Martial`，兼作觉醒标记），坐标避让 G_MO_Fire(10.7, 0.0) 取 (10.7, 0.6)。
- 解锁机制零 C# 改动：`TalentTreeDef.Unlock` 既有 hediff 分支自动挂标记 hediff。
- 重跑 `python tools/build_mmt_talent_trees.py` 落盘生成物，`--check` 幂等。

## 三、玩家流程（设计意图）

1. 任意殖民者天生带 Body（IOK 原生），训练/战斗可累积 Practice 与洞察——但洞察即时并入历练池，武术 UI 不可见，体术封顶 0 阶。
2. 通用历练树点出「武术觉醒」（深 7，cost 3）→ Mana 页签放行，Body 页可用，可用历练池点数学门派/招式/编连段。
3. Practice 顶到当前 cap 上限后停涨 → 用亲和调谐凭证「体术突破」→ cap+1 继续修炼，直至 17 阶。

## 四、校验与文档

- 新套件 `tools/validate/martial.py`（`SUITES = {"martial": ...}`）：About.xml 依赖项、天赋树生成物含 G_Martial 且深度 ≥7、标记 hediff 存在、内嵌生成器 `--check`。
- AGENTS.md 同步：IOK 硬依赖条目、Patches/ 三个桥文件、校验名单。

## 五、数值锚点（可调）

| 项 | 值 | 说明 |
|---|---|---|
| 战斗 XP | +1/次成功招式 | Temper(combat=true) 调用即一记 |
| 训练 XP | +4/小时 | Temper(combat=false) 按 hours 计 |
| 武术觉醒 cost | 3 历练点 | 对标亲和叶 cost 2、位置更深 |
| 初始体术 cap | 0 阶 | 与 MO 法师觉醒后 0 阶起步一致 |
