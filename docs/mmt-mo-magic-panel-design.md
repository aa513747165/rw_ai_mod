# MMT 魔法面板 × Mana Odyssey 软兼容接入设计

> **2026-12-03 追加（法阵仪式，已实施）**：凭证的「魔核突破」「调谐亲和槽」不再即时生效，改在新建「魔法阵」建筑（`MMT_ManaCircle`，3×3 可通行，建筑分类 MMT_Magic，研究 MMT_Research_ManaRitual）上举行仪式——点击指令后小人自动走到法阵中心（`JobDriver_ManaCircleRitual`），法阵双环反向旋转+呼吸发光（comp PostDraw 水平 quad 自绘），小人走**原版飞行逻辑**悬浮（「仪式升腾」hediff 提供 `MaxFlightTime` stat（人类基础值 0）→ `pawn.flight.StartFlying()`，起飞 50 tick 曲线、悬浮阴影、结束/中断 `ForceLand()` 降落全走 `Pawn_FlightTracker` 原生状态机；2026-12-03 二轮修订，取代初版 DrawPos postfix 补丁方案）+ 粒子环绕，仪式时长结束才调用原 `DoBreakthrough`/`DoTune`（成功才扣凭证，中断零损失）。高阶位按魔核阶带要求法阵**固定槽位**上的仪式构件（机制仿聚能发电机点火充能装置：`PlaceWorker_RitualSocket` 限制构件只能安放在槽位格）——目标阶 3 起四角仪式烛台×4、9 起四边中点魔晶立柱×4、15 起南北双极圣辉水晶塔×2，槽位偏移全走 XML `socketGroups`。校验套件 `tools/validate/mana_ritual.py`。
>
> **2026-12-02 修订（面板路由/法术点/升阶三条需求，已实施，`validate_new.py all` 绿）**：
> 1. **觉醒后不再隐藏历练标签**：`ITab_Pawn_Progress.IsVisible` 隐藏逻辑删除，历练页签与 MO Mana 页签并存；历练 gizmo/页签按钮恒开 MMT 历练天赋树窗口（**不再路由 MO 魔法面板**），亲和觉醒成功后也不再关窗跳图鉴（`TalentTreeUtil.Unlock` 路由段删除）。MO 图鉴/亲和树经觉醒后放行的 MO Mana 页签进入（`ManaColonistRng.ItabVisiblePostfix` 逻辑不变：AttunedCount>0 才显示）。
> 2. **历练亲和树（MMTGeneral MO 镜像）整体移除**：删除 `ManaTreeInject.cs`/`ManaTreeSync.cs`、生成物 `MMT_MagicTree_General.xml`/`MMT_Spells_General.xml`/`MMT_Hediffs_ManaSpells.xml`、Keyed `MO_Affinity_MMTGeneral`（文件删）、映射表 `moSpells` 段与生成器镜像产出；4 个历练法术（ManaBolt/Aegis/Hone/ManaLance）随镜像一并删除。本文 §六（「一棵树，两种渲染」）自此**作废**，历练天赋树只走 MMT 自有窗口渲染。§一需求 6 的「法师 → MO 魔法面板」路由同步作废。
> 3. **法术点仅历练等级产出**：`ManaPointsBridge` 的 sweep 由「并入历练池」改为「直接清零」——MO 的全部给点路径（Begin 初始点/PayStages 阶位点/冥想 MTB/施法计数/Dev）对殖民者一律丢弃，唯一来源 = 历练升级每级 +1。本文 §八「获取归池」描述以此为准。
> 4. **MO 升阶改为经验满后用物品突破**：新增 `ManaStageGate.cs`（`CompManaCore.Reached` prefix，殖民者 refined 钳在当前阶位顶部，MO 自动升阶锁死；旧档已跨阶静默收养不回退；敌人不变）+ `ManaBreakthrough.cs`（`CompProperties_ManaBreakthrough` 复用亲和调谐凭证 MMT_ClassToken：经验满槽后指令栏/右键「魔核突破」消耗 1 个升一阶，走桥 `TryBreakthrough` 触发 MO 原生升阶通告，附赠阶位法术点立即清零）+ Debug「MO 魔核经验充满」。突破/钳制/进度读取全部走桥反射（`StageGateAvailable` 独立降级）。
>
> 前置调研：`docs/mmt-mana-odyssey-research.md`；融合路线决策：`docs/mmt-mana-fusion-plan.md`（本文是其「历练树/职业接入」分支的落地方案）。
> 状态：**已实施**（2026-11-30，P0–P6 全部落地，`tools/validate_new.py all` 绿）。**2026-11-30 二轮澄清修订**：最终设计 =「**一棵树，两种渲染**」——历练天赋树与历练亲和树是同一个东西，主数据为 MMT TalentNodeRecord（67 节点），MO 侧由生成器镜像出整树 `MagicTreeDef`；历练树重新设计为**单向攀爬纯树**（不再沿用旧星座网布局）；新增 `ManaTreeSync.cs` 状态同步层。见 §六。
> 遗留打磨：MMTGeneral 树徽章贴图（`GrimoireArt` 对未知亲和的兜底行为未游戏内验证，可能空白）、家族树主题重构（框架保留未生成）、历练法术扩充（首发 4 个骨架）、亲和节点图标为 Isekai 复用占位。
> 实施偏差说明：`SummonTurret.cs`（CompMMTSummonTurret）按原计划删除——核实 SkillFX 炮塔召唤只用原版 CompLifespan，不依赖它；`MMTAbilityUtil`（目标筛选/Hediff 施加）是 SkillFX 光环/增益的共用工具，抢救至 `SkillFX/AbilityUtil.cs`；`MMT_FastReleaseSD/MMT_FireBurn/MMT_FireWooshSD` 三个在用 SoundDef 迁至 `MMT_Sounds_SkillFX.xml`；家族树改为不生成（框架保留），与 §7.1「家族树框架保留」一致。

## 需求（已与用户确认）

1. 新建 MMT 自建「魔法面板」入口，并把 MMT 通用历练树放进统一体系统管；
2. 通用历练树新增「亲和觉醒」节点：消耗天赋点**定向**解锁指定 MO 亲和（绕过 MO 原生权重 RNG）；
3. 亲和觉醒节点在该亲和**本体与全部分歧变异中等概率随机觉醒其一**（占一格亲和槽；如「圣光」节点在 圣光/月光/棱光/日耀 中随机一个。2026-12-01 用户改为单解锁，原"本体+随机分歧双解锁（Steal 不占槽）"作废）；
4. 解锁时若小人不是法师则同时觉醒（`Awaken`），获得 MO 全部魔法功能（法力条/法术 gizmo/魔核阶位体系）；
5. 亲和槽通过**复用职业凭证物品**（`MMT_ClassToken`）解锁：右键使用消耗凭证 → +1 槽（**2026-12-23 修订**：改为法阵仪式调谐，且凭证分初/高/传奇三档——`MMT_ClassToken` 改名「初级凭证」，`MMT_ClassTokenAdvanced` 高级，`MMT_ClassTokenLegendary` 传奇；MO 与武术额外槽第 1/2/3 次扩槽分别用初/高/传奇，魔核与体术突破按当前阶 0~5/6~11/12~16 分别用初/高/传奇；委托凭证掉落改为概率掷点：初级碎片全阶段/成品 B 起，高级碎片 B 起/成品 S 起，传奇碎片 S 起/成品 SSS 起，碎片 50%（1~2 个）、成品 40%（1 张），三档独立碎片各 3 合 1，规则见 `ManaTokenTiers.cs`、`GuildQuestRank` 与校验 `token_tiers`）；
6. **面板路由**：未解锁亲和时打开「魔法面板」= MMT 历练天赋树；解锁（成为法师）后打开 = MO 魔法面板（`Window_Grimoire`，委托打开不克隆）；历练天赋树移入亲和树体系（作为一棵亲和树出现在 MO 树窗口）；屏蔽 MO 原生面板入口（`ITab_ManaCore`）；
7. **殖民者 RNG 屏蔽**：殖民地小人不参与 MO 出生法师/亲和 roll，也不用 `AttuneRandom`；敌人逻辑完全不变；
8. **通用历练树按 MO 亲和树结构重做（路线 A：真融入）**：MMT 自带 `MagicTreeDef` + MO 格式 `SpellDef` 注入 MO 树体系，与其它亲和树并列；法术走 MO 原生 5 级强化；
9. **ROM 职业逻辑全移除**：C# 逻辑、生成物 Def、生成器/校验器全部删除，只保留贴图/UI/音频资源；不保旧档兼容；
10. **天赋点与 MO 法术点统一为「历练池」**：不改 MO 内部逻辑，用 Harmony 接管读写边界——获取归池、显示走池、扣除扣池；历练等级上限 1000，经验系数增长，来源 = 任务/冥想/施法/击杀。

## 硬约束

- ~~MMT 独立 mod，**不硬依赖 MO**：全部接入走软兼容（反射 + 公开 API + Harmony 手动挂点），MO 未安装时静默跳过、相关 UI/comp 隐藏；~~（2026-12-11 起 MO 转为**硬依赖**——MO 召唤生物 Boss 体系落地后 About.xml 已声明 modDependency；魔法面板侧的反射桥实现保留未动，但缺席分支实际不会再触发）
- 已获 MO 授权可使用其资源；~~MO 侧零 XML 改动、零编译期依赖~~（2026-12-11 例外：MO 转硬依赖，csproj 新增 AManaOdyssey.dll 编译期引用供 Boss 施法管线调用；2026-12-17 起 Boss 体系改为全自建克隆 race，MO 侧 XML 补丁只剩 `1.7/Patches/MMT_Patch_MOSummonBoss.xml` 一条 think tree LordDuty 追加——只插入 MMT 自有节点、不改 MO 现有节点）；
- XML PatchDef 不用于 MO 的 Def（MO 缺席会报错）；MMT 自带的 MO 格式 Def（MagicTreeDef/SpellDef）一律带 `MayRequire="JellyCreative.AManaOdyssey"`；
- defName `MMT_` 前缀（MO 树亲和 key 例外：`MMTGeneral`，见 §五）；C# 注释/日志中文；
- 通用树 XML 是生成物，只能改 `tools/data/mmt_talent_tree_mapping.json` 后重跑 `tools/build_mmt_talent_trees.py`。

---

## 一、总体架构

新增一层反射桥 `ManaOdysseyBridge`（静态类，MO 缺席时 `Available=false`，全部 API 失败安全），四个接入面：

```
┌─ 天赋树（通用树 17 个亲和觉醒节点）── TalentTreeUtil.CanUnlock/Unlock ─┐
│                                                                        ├─► ManaOdysseyBridge ──► MO CompManaCore（反射）
├─ 面板路由 gizmo「魔法面板」：非法师 → Window_MagicPanel（MMT 历练树）    ─┤        │
│  法师 → Window_Grimoire.Open（委托 MO）                                ─┘        │
├─ 物品 comp CompManaSlotTune（职业凭证右键调谐槽位）──────────────────────────────┘
│
├─ ManaTreeInject（亲和树注入 patch）：Spellforge.Own / IsAttuned ──► MO 树窗口出现「历练」亲和树
├─ ManaTreeSync（镜像状态同步 patch）：LevelOf/CostOf/StageFor/Learn/Panel ──► 主数据 PawnProgress 单一真源
├─ ManaPointsBridge（历练池 patch）：Begin/GainPoints/SpellPoints/Learn ──► CompPawnProgress.talentPoints
└─ ManaColonistRng（RNG 屏蔽 patch）：Roll / AttuneRandom ──► 殖民者非法师出生，敌人不变
```

- 无编译期依赖：`GenTypes.GetTypeInAnyAssembly` + `AccessTools` 成员缓存，模式沿用现有 `Source/MyModeTest/Patches/ManaOdysseyCompat.cs`；
- MO 未安装：gizmo 直接开 MMT 历练树窗口（天赋树不依赖 MO），亲和节点 Locked 带说明，凭证 comp 静默，全部 MO patch 不挂载；
- 所有 patch 按 `Faction.OfPlayer` 分流：殖民者走 MMT 规则，NPC/敌人走 MO 原生逻辑。

**MO 侧已核实挂点**（`D:\SteamLibrary\steamapps\workshop\content\294100\3846855664\Source\AManaOdyssey`，v1.0.1，只读）：

| 用途 | 位置 |
|---|---|
| 魔核 comp | `Core/CompManaCore.cs`：`Awaken(bool)` :789、`CanAttune/Attune` :682/:685、`AttuneRandom` :697、`DevAddSlot` :708、`Kind` getter（懒 roll 写 `attuneKind`）:559、`AffinitySlots` :587、`IsAttuned` :593、`Learn` :853、`LearnForged` :869、`SpellPoints` getter :482、`Begin` :490、`GainPoints` :511、`Roll` :1245、`SpellCast` 静态事件 :773、`Meditating` :440 |
| 树构建 | `Core/MagicTree.cs`：`For(affinity)` :95（从 `MagicTreeDef.For` Def 查找构建） |
| 树 Def | `Core/MagicTreeDef.cs`：`MagicTreeDef`（affinity/nodes/links/tierHeight）、`PassiveEffect`/`PassiveStat` 枚举 |
| 树窗口切换器列表 | `Forge/Spellforge.cs`：`Own(pawn)` :298（public static，返回新列表） |
| 亲和命名 | `Core/MagicTraitDef.cs`：`Affinities.Label(key)` :137 = `("MO_Affinity_"+key).Translate()` |
| MO 窗口 | `UI/Window_Grimoire.cs`：`Open(pawn, fromTree)` :132；`UI/Window_MagicTree.cs`：`Open(pawn, affinity)` :125，学习入口 `core.Learn` :1859 |
| MO 面板入口 | `UI/ITab_ManaCore.cs`：`ITab_ManaCore` :30 |
| packageId | `JellyCreative.AManaOdyssey`（MayRequire 用） |

**MO 基础亲和实为 17 个**：Primary 4（Fire/Water/Earth/Wind）、Secondary 7（Wood/Lightning/Cloud/Explosion/Metal/Ice/Blood）、Primordial 6（Light/Dark/Star/Time/Death/AntiMagic）。校验器内嵌此白名单。

---

## 二、反射桥 `Source/MyModeTest/Patches/ManaOdysseyBridge.cs`（新建）

### 初始化与降级

```csharp
public static class ManaOdysseyBridge
{
    public static bool Available { get; private set; }     // 核心成员探测成功（comp/Awaken/Attune/Steal/DevAddSlot/attuneKind 字段）
    public static bool UIAvailable { get; private set; }   // Window_Grimoire.Open / Window_MagicTree.Open 探测成功（独立降级）
    public static void TryInit();  // MyModeTestMod 构造函数 PatchAll() 后、与 ManaOdysseyCompat.TryPatch(harmony) 并列调用
}
```

- `TryInit` 分两级：核心成员任一缺失 → `Available=false` + `Log.Warning`（MO 版本变动兜底）；窗口 Open 缺失仅置 `UIAvailable=false`，面板路由退化为只开 MMT 历练树窗口。任一级失败都不影响 MMT 其他功能。
- 缓存（私有）：`coreType`；PropertyInfo/MethodInfo：`IsMage`、`Awaken(bool)`、`CanAttune(string)`、`Attune(string)`、`Steal(string)`、`Kind`(getter)、`IsAttuned(string)`、`AffinitySlots`、`AttunedCount`、`AttunedAffinities`、`Stage`、`SpellPoints`、`SyncTraits`、`Meditating`、`SpellCast`(event)；FieldInfo：`attuneKind`、`extraSlots`、`spellPoints`；静态：`Affinities.All`(getter)、`Affinities.Get(string)`、`Affinities.Label(string)`；窗口 `Open` 方法。

### 亲和元数据 DTO（不向 MMT 泄漏 MO Type）

```csharp
public struct AffinityMeta { public string key; public string label; public string kind; public Color color; public string parent; }
public static IReadOnlyList<AffinityMeta> AllAffinities();   // Affinities.All 反射遍历 + Label(key) 反射静态调用
public static List<string> DivergentsOf(string baseKey);     // All 中 parent==baseKey 的分歧亲和 key
```

### comp 读取（pawn 维）

```csharp
public static bool TryGetCore(Pawn pawn, out object core);
public static bool IsMage(Pawn pawn);
public static int AffinitySlots(Pawn pawn);
public static int AttunedCount(Pawn pawn);
public static bool IsAttuned(Pawn pawn, string key);
public static int ExtraSlots(Pawn pawn);        // 反射读 extraSlots（MO 序列化字段 moExtraSlots，读档安全）
public static int Stage(Pawn pawn);
public static List<string> AttunedAffinities(Pawn pawn);
```

### 行为 API

```csharp
public const int MaxExtraSlots = 3;
public const string GeneralTreeKey = "MMTGeneral";   // MMT 历练亲和树的 MO 亲和 key（§五）
public static bool GrantAffinity(Pawn pawn, string affinityKey, out string failReason);
public static bool AddSlot(Pawn pawn, out string failReason);   // extraSlots<MaxExtraSlots → DevAddSlot
public static bool OpenGrimoire(Pawn pawn, string fromTree = null);  // Window_Grimoire.Open 静态反射
public static bool OpenMagicTree(Pawn pawn, string affinityKey);     // Window_MagicTree.Open 静态反射
```

### GrantAffinity 完整流程（核心方法）

1. `TryGetCore` 失败 → `failReason="MO 数据缺失"`；
2. 亲和 key 有效性检查（桥端 `AllAffinities` 已含白名单）；
3. 非法师 → 反射调 `Awaken(quiet:true)`（MO 内部含 `SyncTraits`，raw-mana 觉醒：`mage=true, affinity=null`）；
4. **强制 Kind=Single**：先触发 `Kind` getter（MO 懒 roll 写入 `attuneKind` 字段，序列化键 `moAttuneKind` 默认 -1），若结果为 0（Unattuned，此时 0 槽无法 Attune）则 `attuneKindField.SetValue(core, 1)`，再调 `SyncTraits()` 刷新（其内部 memo 比对幂等，重复调安全）；
5. `CanAttune(key)` 检查（内含 `AttunedCount < AffinitySlots`），失败带原因（「亲和槽已满 X/Y」「已调和该亲和」）；
6. `Attune(key)` 定向占槽；
7. **组内随机**（2026-12-01 改）：`[本体] + DivergentsOf(key)` 等概率 `TryRandomElement` 取一 → `Attune(picked)`（分歧亲和同在 `Affinities.All`，可走 `Attune` 占槽、计入 `AttunedCount`，面板路由/槽位口径不受影响）；命中分歧时消息点明所属本体（「月光」（圣光 系分歧变异））；
8. 主消息 `PositiveEvent` + 音效反馈（MMT 既有先例）。

---

## 三、天赋树亲和觉醒节点

### 3.1 `Source/MyModeTest/Progression/TalentTreeDef.cs`（修改）

- `TalentNodeRecord` 新增字段：`public string moAffinity;`（MO 亲和 key）。**不新增 `TalentNodeType` 枚举**——节点保持 `Notable` 类型，复用现有图标/着色/尺寸体系，XML 与生成器无需枚举扩展，仅以 `moAffinity` 非空判定。
- `TalentTreeUtil.CanUnlock` 插入门禁段（`moAffinity` 非空时）：
  - `!ManaOdysseyBridge.Available` → failReason「需要安装 Mana Odyssey」，节点 Locked（MO 缺席节点仍生成但不可点，静默降级）；
  - 已调和该亲和 → 「已调和该亲和」；
  - 无空槽（`AttunedCount >= AffinitySlots`）→ 「亲和槽已满（X/Y），可用职业凭证调谐扩槽」。
- `TalentTreeUtil.Unlock` 在扣点/登记**之前**插入：

```csharp
if (!string.IsNullOrEmpty(node.moAffinity)
    && !ManaOdysseyBridge.GrantAffinity(pawn, node.moAffinity, out string moFail))
{
    Messages.Message("亲和觉醒失败：" + moFail, MessageTypeDefOf.RejectInput, false);
    return false;   // 未扣点未登记，无脏状态
}
```

- `free=true` 路径不受影响（`GrantAffinity` 自身含 `CanAttune` 检查）。
- **已知限制**：`RefundAll` 洗点不退 MO 侧亲和（MO 无安全单亲和移除 API，仅 `DevResetAttunement` 全清）。亲和节点洗点仅返还天赋点，MO 亲和保留。

### 3.2 `tools/data/mmt_talent_tree_mapping.json`（人工维护点）

generalTree.nodes 新增 1 入口 + 17 亲和节点：

| 节点 | nodeId | 类型 | cost | 说明 |
|---|---|---|---|---|
| 入口 | `G_MO0`「奥术启蒙」 | Minor | 1 | effects 占位 `PsychicSensitivity ×1.03`（保持生成器「effects 或 perk 二选一」校验不破）；坐标 (0,-7)，连线 `G_Start~G_MO0` |
| Primary ×4 | `G_MO_Fire/Water/Earth/Wind` | Notable | 2 | `moAffinity` 对应 key，无 effects/perk |
| Secondary ×7 | `G_MO_Wood/Lightning/Cloud/Explosion/Metal/Ice/Blood` | Notable | 3 | 同上 |
| Primordial ×6 | `G_MO_Light/Dark/Star/Time/Death/AntiMagic` | Notable | 4 | 同上 |

- cost 按 MO 稀有度阶梯（Primordial 最贵，高于 ClassUnlock 原 3 点体现稀缺）；
- 布局：现有生存支（y≈-2..-5）下方扇形展开——Primary 4 个 y=-8.2（x=-5.4,-3,-0.6,1.8）；Secondary 7 个 y=-9.6（x=-6.6..4.2 步长 1.8）；Primordial 6 个 y=-11（x=-5.4..4.2 步长 1.9）。connections：`G_MO0~G_MO_xxx` 各 1 条共 17 条，全部直连入口，横向不互连；
- 图标：复用 Isekai 授权集 `UI/TalentTree/Icons/*` 元素类图标；也可使用MO 贴图；如果没有合适可以AI生成先使用占位图后写AI生图描述由用户替换。

### 3.3 `tools/build_mmt_talent_trees.py`（修改）

- `build_general`：透传 `moAffinity` 字段进 node dict；校验规则放宽为「perk / effects / moAffinity **至多其一**」；
- `emit_node`：输出 `<moAffinity>Fire</moAffinity>`（DirectXmlToObject 按字段名自动映射，C# 侧零解析代码）；
- 重跑生成器（含 `--check` 幂等校验）更新生成物 `1.7/Defs/TalentDefs/MMT_Talents_General.xml`（勿手改）。

---

## 四、面板路由与窗口（需求 6）

### 4.1 `Source/MyModeTest/Progression/TalentTreeWindow.cs`（重构，行为零变化）

把 `Window_TalentTree` 四区绘制抽为非 Window 组件：

```csharp
public class TalentTreePanel   // 同文件内新类，可嵌入任意 IMGUI 容器
{
    public TalentTreePanel(Pawn pawn);
    public void Draw(Rect rect);   // 原 DoWindowContents 主体：DrawTabs/DrawCanvas/DrawDetail/DrawFooter
    // 状态迁入：comp/currentTree/selected/pan/zoom/dragging/detailScroll/panByTree/zoomByTree/chainCache
}
public class Window_TalentTree : Window  // 薄壳：构造建 panel，DoWindowContents 调 panel.Draw(inRect)
```

所有私有绘制方法、GL 画线、裁剪、平移缩放逻辑原样搬入 panel，纯搬移不改逻辑。

### 4.2 `Source/MyModeTest/Progression/MagicPanelWindow.cs`（新建）

```csharp
public class Window_MagicPanel : Window
{
    public Window_MagicPanel(Pawn pawn);
    public override Vector2 InitialSize => new Vector2(UI.screenWidth * 0.9f, UI.screenHeight * 0.85f);
    // 只含一页：历练天赋树（TalentTreePanel 实例 .Draw(rect)）
    // 不设亲和图鉴页签——法师态面板整体委托给 MO（需求 6）
}
```

### 4.3 打开入口与路由（`Source/MyModeTest/Progression/PawnProgress.cs` 修改）

`CompPawnProgress.CompGetGizmosExtra` 增加 `Command_Action`「魔法面板」（不套用 talentPoints>0 条件；MO 缺席也可开历练树）：

```csharp
action = () =>
{
    if (ManaOdysseyBridge.Available && ManaOdysseyBridge.IsMage(pawn))
        ManaOdysseyBridge.OpenGrimoire(pawn);        // 法师：MO 魔法面板（含树窗口入口）
    else
        Find.WindowStack.Add(new Window_MagicPanel(pawn));  // 未觉醒：MMT 历练天赋树
};
```

`ITab_Pawn_Progress.FillTab` 增加「打开魔法面板」按钮，同路由。

### 4.4 屏蔽 MO 原生面板入口

`ITab_ManaCore.IsVisible` patch（postfix 或 prefix 短路）：pawn 为玩家殖民者时恒 false。MO 的图鉴/树窗口只经 MMT gizmo 路由打开，避免双入口。

---

## 五、殖民者 RNG 屏蔽（需求 7）`Source/MyModeTest/Patches/ManaColonistRng.cs`（新建）

- `CompManaCore.Roll()` postfix（MO `:1245`，出生 roll 唯一入口）：`pawn.Faction == Faction.OfPlayer` 时反射强制 `mage=false`、`affinity=null`、`refined=0`。`rolled` 保持 true（roll 只发生一次），天赋树 `Awaken` 路径（直接置 `mage=true`）不受影响；敌人 roll 原样。
- `CompManaCore.AttuneRandom()` prefix（MO `:697`）：殖民者返回 null（殖民者只能走天赋树定向觉醒，MO 图鉴的空槽 RNG 填充对殖民者事实上失效）；敌人原样。
- 招募/俘虏转化的敌方法师：Roll 在其敌对时已发生，保留法师身份（视为特性：招到法师是奖励）。

---

## 六、历练亲和树 = 历练天赋树（需求 8 最终设计：一棵树，两种渲染）

**核心结论（2026-11-30 二轮澄清）**：只有一棵树。历练天赋树就是历练亲和树，主数据是 MMT `TalentNodeRecord`（49 天赋节点 + 18 觉醒节点 = 67，内容/cost 全保留）；有 MO 时由生成器把整棵树镜像成 `MMTGeneral` 的 MO `MagicTreeDef`（「只仿 MO 亲和树的格式，内容全是 MMT 的」），觉醒后打开魔导书时它作为一棵亲和树出现在 MO 树切换器并默认选中；无 MO 时镜像 def 被 MayRequire 整批跳过，回退 MMT 自有面板渲染主数据，功能完整（18 个觉醒点因 §三门禁 Locked，符合预期）。

### 6.1 单向攀爬纯树（2026-11-30 重设计，取代旧星座网布局）

> **2026-12-03 修订（取代本节布局结论）**：MO 镜像移除后单向攀爬约束失去意义，历练树重设计为**散状星座布局**——17 条亲和主题支路从 `G_Start` 放射（角度均分 360°、奇偶支路首环半环错位、节点带垂直抖动），每条支路 **≥6 个主题中间节点**（原初六系 7 个）后接亲和觉醒叶子，中间节点被动贴合该亲和法术特点（如水/光=医疗/心情/愈合，火=命中/瞄准，土=护甲/忍痛）。全树 126 节点 125 边，总花费 ≈163 点（满级 199 点内）。`G_MO0` 中枢节点取消，支路直出 Start。生成器校验改为：纯树 + 觉醒叶子 + 支路深度 ≥6（删除 y 单调校验）。本节其余内容为历史存档。

旧树是星座网（连线双向、有横向/向下边），直接镜像会违反 MO「连线全向上、从下方已学节点解锁」的规则。用户确认后重设计为**单向攀爬纯树**：

- **纯树**：67 节点 66 边，每节点恰一个父节点。此约束下 MO 原生 `Open()`（从下方已学节点解锁）与 MMT 邻接规则可证明等价，无需可达性补丁；
- **全向上**：离 `G_Start` 远的一端 y 严格更小（MMT 坐标系 y 递减 = MO 树像素系向上）；
- **觉醒节点全为叶子**：18 个亲和觉醒节点分布嵌在六条分支（战斗：火/爆裂/血/死，灵能：雷/星/时，工作：地/木/金，生存：水/冰/反魔法，社交：风/云，中枢：光/暗），不占主链——亲和槽门禁（§三）不能阻塞天赋推进；
- 六大分支：工作/生存/中枢觉醒/灵能/社交/战斗，从 `G_Start` 扇形展开；
- 结构硬约束写入生成器 `check_tree_structure`（纯树、攀爬、觉醒叶子、法术节点闭合），改布局必过校验。

### 6.2 MO 镜像生成（`tools/build_mmt_talent_trees.py` 产出，勿手改）

`1.7/Defs/MagicTreeDefs/MMT_MagicTree_General.xml`（整 def 带 `MayRequire="JellyCreative.AManaOdyssey"`）：

- `affinity=MMTGeneral`，`core 0,336`，坐标换算 `moPos = (x×100, y×100+280)`（MMT 1 单位 = 100 树像素，rank 1.4 单位 = 140px = MO 一行 tier 高度，`G_Start` 落在 core 上方 56px）；
- 节点类型映射：Start→Small，Minor/Notable→Notable（MO 小被动不显示名称，全树升 Notable 保证 67 个中文名全部可见），Keystone→Keystone；label 全量透传；
- links：`core G_Start` + 全部主数据连线（按 y 排低端在前）+ 法术挂接；
- **法术节点**：映射表 `moSpells` 段定义 4 个法术（ManaBolt←G_Start、Aegis←G_S1、Hone←G_C1、ManaLance←G_C5），只存在于 MO 镜像——法术的已学状态与 5 级强化走 MO 原生体系（`CompManaCore.spells`），tier 阶位门禁（Novice/Adept/Expert → stage 0/3/6）原生生效；
- 泛用属性天赋（工作速度/命中等 MO `PassiveStat` 表达不了的）不进镜像 effects——学习时由 `TalentTreeUtil.Unlock` 挂 MMT Hediff 加 stat，效果与旧版一致；
- MO 的 `MagicTree.For("MMTGeneral")` 从 DefDatabase 自动构建成树（`MagicTree.cs:95-135`），零 C# 参与。

### 6.3 C# 注入 `Source/MyModeTest/Patches/ManaTreeInject.cs`

桥探测失败则全部不挂载：

- `Spellforge.Own(pawn)` postfix（`Spellforge.cs:298`，树窗口切换器列表的唯一来源）：pawn 为玩家殖民者法师时向返回列表追加 `"MMTGeneral"`（返回值是每次新建的 List，可安全修改）→ 树窗口切换器出现「历练」树徽章，点击即切换。
- `CompManaCore.IsAttuned(string key)` postfix（`CompManaCore.cs:593`）：`key=="MMTGeneral"` 且 pawn 为玩家殖民者法师 → true。MO 的 `Learn` 门禁（`IsMage && IsAttuned && CanLearn`，`:856`）由此通过；`AttunedCount`/槽位计算不经过 `IsAttuned` 的该分支（MMTGeneral 永不进入 attuned 列表），槽位占用为零。
- 命名：`1.7/Languages/ChineseSimplified/Keyed/` 增加 `MO_Affinity_MMTGeneral` = 「历练」——MO 的 `Affinities.Label` 直接按 `("MO_Affinity_"+key).Translate()` 命中（`MagicTraitDef.cs:137`），切换器标签、提示全通。

### 6.4 状态同步 `Source/MyModeTest/Patches/ManaTreeSync.cs`（新建）

**PawnProgress 是唯一真源**，MO 树只是主数据的渲染；禁止反向双写。五个补丁只作用于 `affinity==MMTGeneral` 的被动节点（法术节点不拦截）：

| 补丁 | 作用 |
|---|---|
| `CompManaCore.LevelOf(tree,node)` postfix | 「已学」显示读 `PawnProgress.unlockedTalents`（0/1） |
| `MagicTree.CostOf(node)` postfix | 费用显示 = 映射表 cost（覆盖 MO 被动统一价 1/2/3） |
| `MagicTree.StageFor(node)` postfix | 历练被动恒 0，不吃 MO 魔核阶位门禁 |
| `CompManaCore.Learn(tree,node)` prefix | 学习改道 `TalentTreeUtil.Unlock`（扣历练池/挂 Hediff/亲和觉醒触发 GrantAffinity），跳过 MO 原逻辑；成功后把物化的 spellPoints 同步为扣后余额，避免 ManaPointsBridge 写回覆盖 |
| `Window_MagicTree.Panel()` postfix | 详情面板补 MMT 节点中文名与描述（反射私有嵌套类 PanelText 字段） |

学习门禁复用 `TalentTreeUtil.CanUnlock` 全量规则（邻接/点数/亲和槽/已调和），MO 侧余额显示经由历练池 patch（§八）天然一致。

### 6.5 面板路由微调（需求 6 补充）

`CompPawnProgress.OpenMagicPanel`：法师态 `OpenGrimoire(pawn, "MMTGeneral")`——MO 图鉴打开时默认选中历练树（`Window_Grimoire.cs:188` `Pick(SpotOf(fromTree) ?? ...)`）；觉醒节点解锁的其他 MO 亲和树在旁边并列。

### 6.6 已知风险

- `GrimoireArt.For("MMTGeneral")`（树窗口徽章贴图查找）对未知亲和 key 的兜底行为未验证，可能渲染空白/回退 Mana 视觉——首发接受，打磨时按需补 MMT 贴图注入 patch。
- MO 树画布不画 Minor 形状区分（全树 Notable 圆点）、被动节点无效果行（效果在 MMT Hediff 里，描述经 Panel postfix 注入）——观感与 MO 原生树略有差异，接受。

---

## 七、ROM 职业逻辑全移除（需求 9）

只删逻辑与生成物，保留资源；不保旧档（旧档有职业数据的小人读档会报红字，接受）。

### 7.1 删除清单

- C#（约 2220 行）：`Progression/PawnClass.cs`（475）、`Progression/ClassAbilityEffects.cs`（1607）、`Progression/SummonTurret.cs`（138）。
- 引用清理（77 处，6 文件）：`Progression/TalentTreeDef.cs`（ClassUnlock 节点类型及逻辑，26 处）、`Progression/TalentTreeWindow.cs`、`Progression/PawnProgress.cs`（`classDef` 字段、gizmo）、`Quests/GuildQuest.cs`、`Quests/RpgQuestChain.cs`。
- 生成物 Def：`1.7/Defs/AbilityDefs/MMT_Abilities_RoM_*.xml`×37、`HediffDefs/MMT_Hediffs_RoMClasses.xml`、`HediffDefs/MMT_Hediffs_ClassSystem.xml`、`ThingDefs_Misc/MMT_Projectiles_RoM.xml`、`Misc/MMT_GameConditions_RoM.xml`、`SoundDefs/MMT_Sounds_RoM.xml`、`Effects/MMT_Flecks_RoM.xml`、`ThingDefs_Buildings/MMT_Buildings_RoMSummons.xml`。
- 工具链：`tools/build_mmt_rom_classes.py`、`tools/data/mmt_rom_class_mapping.json`、`tools/validate/rom_classes.py`。
- 天赋树：`build_mmt_talent_trees.py` 摘除 ClassUnlock 支持；`mmt_talent_tree_mapping.json` 删职业节点；**家族树节点当前由 rom mapping 的 abilities 自动铺**，生成器改为只铺 effects/perk 类节点，家族树框架保留（主题级重构为后续待办）。
- **保留**：`1.7/Textures/UI/RoM`、`1.7/Textures/Things/Projectile/RoM`、`1.7/Textures/Things/Fleck/RoM`、`1.7/Sounds/RoM` 全部资源。

### 7.2 联动改动

- `MMT_ClassToken`：摘除职业用途 comp，改挂 `CompProperties_ManaSlotTune`（§八需求 5 落点）；label/description 同步改写为亲和槽调谐用途。
- 全局 grep 清扫职业 hediff/能力残留引用（PawnKindDefs、enemypools、dungeon、quest 奖励等），校验器加 ROM 残留扫描兜底。

---

## 八、历练池统一与 1000 级系统（需求 10）

统一池 = `CompPawnProgress.talentPoints`（历练池）。**不改 MO 内部逻辑**，只在读写边界挂 Harmony patch，全部按 `Faction.OfPlayer` 分流，NPC 训练（`TrainAsNpc`/`Spend` 直读字段）不受影响。

### 8.1 点数池桥 `Source/MyModeTest/Patches/ManaPointsBridge.cs`（新建）

- **获取归池（sweep）**：`Begin()`（`:490`）与 `GainPoints(int,string)`（`:511`）postfix——殖民者：把 `spellPoints` 字段当前值并入 `talentPoints` 后字段清零。天然覆盖全部获取路径（初始点 StartingPoints、阶位点 PayStages、冥想 MTB、施法计数、DevAddPoints），MO 内部何时给点无需关心。
- **显示走池**：`SpellPoints` getter（`:482`）postfix——殖民者返回 `talentPoints`；MO 树窗口钱袋、ITab_ManaCore、图鉴全部显示历练池。
- **扣除物化**：`Learn(tree,node)`（`:853`）与 `LearnForged(spell,cost)`（`:869`）——prefix 把 `spellPoints` 字段物化为 `talentPoints` 当前值；postfix 把字段余额写回 `talentPoints`（不小于 0）并清零字段。MO 自己的余额检查与扣费原样运行，实际扣的是历练池；点不够时 MO 原样拒绝。
- 非玩家派系 pawn：三个 patch 全部直接放行，MO 原逻辑一字不动。

### 8.2 1000 级历练系统（`PawnProgress.cs` 改造）

- `MaxLevel` 60 → **1000**；`XpForLevel` 保持幂系数增长形态（`系数 × n^1.5`，常量按 1000 级长线节奏重定，实施时定数值）；`XpTable` 构建上限、ITab/窗口显示同步。
- 升级给点逻辑保留——每级给的天赋点即入历练池（与 MO 法术点同池）。

### 8.3 经验来源

| 来源 | 接法 |
|---|---|
| 击杀/技能/杂项 | 既有 `TalentXPPatches` 全源 XP 钩子，不动 |
| 施放法术 | 反射订阅 MO 公开静态事件 `CompManaCore.SpellCast`（`:773`，`Action<Pawn, SpellDef>`），零 patch；按法术 tier 给经验 |
| 冥想 | comp tick 经桥轮询 `Meditating` 属性（`:440`），冥想中按 tick 折算 AddXp（与 MO 精炼效率解耦，纯历练经验） |
| 任务 | 公会委托等既有奖励链接管 `AddXp` |

---

## 九、凭证槽位调谐（需求 5）`Source/MyModeTest/Progression/ManaSlotTune.cs`（新建）

```csharp
public class CompProperties_ManaSlotTune : CompProperties
{
    public int maxExtraSlots = 3;
    public CompProperties_ManaSlotTune() { compClass = typeof(CompManaSlotTune); }
}
public class CompManaSlotTune : ThingComp
{
    // 右键 FloatMenu 优先（贴合「右键使用」，API 同既有 CompFloatMenuOptions 模式）：
    public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
    // 条件：Bridge.Available && selPawn 玩家殖民者 && 凭证在背包
    //        && Bridge.ExtraSlots(selPawn) < Props.maxExtraSlots
    // action：消耗背包凭证 ×1 → Bridge.AddSlot(selPawn, out fail)（内部 DevAddSlot，extraSlots++）
    //         → 消息「亲和槽调谐完成（槽位 X→Y）」；先计数后消耗，失败不扣

    // Gizmo 兜底（物品被选中时显示）：
    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    // Bridge 缺席 / 达上限 yield break（MO 缺席静默）
}
```

### XML 改动：`1.7/Defs/ThingDefs_Items/MMT_Items_ClassToken.xml`

`MMT_ClassToken` ThingDef 摘除职业 comp 后增加：

```xml
<comps>
  <li Class="MyModeTest.CompProperties_ManaSlotTune">
    <maxExtraSlots>3</maxExtraSlots>
  </li>
</comps>
```

label/description 改写为亲和槽调谐用途；`orderedTakeGroup MMT_ClassRitual(max 25)` 不变。

---

## 十、校验套件 `tools/validate/mana_bridge.py`（新建）

注册 `SUITES = {"mana_bridge": validate_mana_bridge}`，由 `tools/validate_new.py` 聚合：

1. `MMT_Items_ClassToken.xml` 含 `CompProperties_ManaSlotTune` 且 maxExtraSlots ≤ 5，无职业 comp 残留；
2. mapping JSON 中 `moAffinity` 节点：key 全在 17 个 MO 基础亲和白名单内；不与 perk/effects 共存；nodeId 前缀 `G_MO_`；cost 在 2..4；
3. 生成物 `MMT_Talents_General.xml` 的 `<moAffinity>` 标签集合与 mapping 一致（`build_mmt_talent_trees.py --check` 亦覆盖）；
4. 连线完整性：`G_MO0` 存在且 17 个亲和节点均有邻接线；
5. `MMT_MagicTree_General.xml` / `MMT_Spells_General.xml` 全部 def 带 `MayRequire="JellyCreative.AManaOdyssey"`；树 def 的 spell 引用与 SpellDef 文件闭合；links 两端 id 存在且全向上；
6. Keyed 翻译含 `MO_Affinity_MMTGeneral`；
7. **ROM 残留扫描**：`1.7/Defs/` 与 `Source/` 中无 `MMT_Abilities_RoM`/`MMT_Hediffs_RoMClasses`/`PawnClass`/`ClassAbilityEffects` 引用。

---

## 十一、分阶段实施

### P0：ROM 移除（需求 9，先做，解锁天赋树重构）

1. 删 C# 三文件 + 清理 6 文件引用；删生成物 Def 与工具链三件套；
2. 天赋树生成器/映射表摘除 ClassUnlock 与家族树 ROM 技能节点，重跑 `--check`；
3. `MMT_ClassToken` 换 comp；全局残留清扫；`validate_new.py all` 绿。

### P1：反射桥 + 亲和觉醒（需求 1–4，原设计不变）

1. `ManaOdysseyBridge.cs` + `MyModeTestMod.cs` 注册 `TryInit()`；
2. 天赋树三件套：`TalentTreeDef.cs`（moAffinity 字段 + CanUnlock/Unlock 分支）、mapping JSON 18 节点、生成器透传 → 重跑。

### P2：RNG 屏蔽 + 面板路由（需求 7、6）

1. `ManaColonistRng.cs`（Roll postfix + AttuneRandom prefix）；
2. `TalentTreePanel` 抽取（零行为变化重构）+ `MagicPanelWindow.cs`（单页历练树）+ gizmo/ITab 路由 + `ITab_ManaCore.IsVisible` patch。

### P3：凭证调谐（需求 5）

`ManaSlotTune.cs` + ClassToken XML comps。

### P4：历练亲和树（需求 8，最终设计「一棵树，两种渲染」）

1. 历练树重设计为单向攀爬纯树（映射表布局+连线重写，节点内容/cost/觉醒节点保留）；
2. 生成器新增 MO 镜像产出 `MMT_MagicTree_General.xml`（整树 67 节点 + moSpells 4 法术，MayRequire 隔离）+ 结构硬校验；
3. `ManaTreeInject.cs`（Own postfix + IsAttuned postfix）+ `MO_Affinity_MMTGeneral` 翻译键；
4. `ManaTreeSync.cs` 状态同步五补丁（LevelOf/CostOf/StageFor/Learn/Panel），主数据 PawnProgress 单一真源；
5. 魔导书默认选中 MMTGeneral（`OpenGrimoire(pawn, GeneralTreeKey)`）。

### P5：历练池 + 1000 级（需求 10）

1. `ManaPointsBridge.cs`（sweep/显示/物化三类 patch）；
2. `PawnProgress.cs`：MaxLevel 1000 + 曲线常量；施法事件订阅、冥想轮询、任务链接 XP。

### P6：校验 + 打磨

1. `tools/validate/mana_bridge.py` 全项；文档/AGENTS.md 同步；
2. 打磨：MMTGeneral 徽章贴图（若 `GrimoireArt` 兜底空白）、分歧觉醒消息视觉强化、Debug 动作（发放亲和槽/觉醒全部亲和）。

---

## 十二、风险与兜底

| 风险 | 兜底 |
|---|---|
| MO 更新改签名 | TryInit 两级降级（核心/UI 独立标志）；全部 Harmony 挂点逐点 try/catch + Log.Warning 跳过，MMT 不崩 |
| MO 未安装 | gizmo 开 MMT 历练树；亲和节点 Locked 带说明；ClassToken comp 静默；MMTGeneral 树/法术 Def 被 MayRequire 整批跳过；全部 MO patch 不挂载 |
| Awaken 后 Kind roll 成 Unattuned（0 槽无法 Attune） | GrantAffinity 先触发 Kind getter 再反射写 attuneKind=1 + SyncTraits 刷新 |
| 旧档兼容 | 反射写的 attuneKind/extraSlots/stolen 全是 MO 自身序列化字段（moAttuneKind/moExtraSlots/moStolen），读档安全；ROM 移除不保旧档（用户已确认接受） |
| 洗点不退 MO 亲和 | MO 无安全移除 API，亲和节点洗点仅返点（设计注明） |
| 组内随机命中已持有亲和 | Attune 前 IsAttuned 检查直接拒，天赋点不扣 |
| 槽位滥用 | Bridge.MaxExtraSlots=3 + comp XML maxExtraSlots 上限双保险 |
| 点数池 patch 漏路径 | sweep 模式挂在 Begin/GainPoints 出口而非各调用点，任何新增给点路径自动被归池；扣除物化在 Learn 边界，MO 内部判断原样 |
| 敌我串扰 | 全部 patch 第一行 `Faction.OfPlayer` 检查，NPC 训练直读私有字段不经过被 patch 的 getter |
| MMTGeneral 徽章贴图空白 | 首发接受，P6 补 GrimoireArt 注入 patch |
| 家族树主题缺失 | ROM 技能节点删除后家族树只余 effects/perk 节点，主题重构列为后续待办 |
