# MMT 魔法面板 × Mana Odyssey 软兼容接入设计

> 前置调研：`docs/mmt-mana-odyssey-research.md`；融合路线决策：`docs/mmt-mana-fusion-plan.md`（本文是其「历练树/职业接入」分支的落地方案）。
> 状态：**设计稿，未实施**。本文只描述设计，不含已落地的代码。

## 需求（已与用户确认）

1. 新建 MMT 自建「魔法面板」窗口，把 MO 魔法面板的全部 UI 功能入口搬进来，并把 MMT 通用历练树放进同一窗口统管；
2. 通用历练树新增「亲和觉醒」节点：消耗天赋点**定向**解锁指定 MO 亲和（绕过 MO 原生权重 RNG）；
3. 解锁某亲和时，其分岐变异亲和（Divergent，如 Fire 的 FrozenFire/Amaterasu/Ghostfire）**随机一个同时解锁**（不占槽）；
4. 解锁时若小人不是法师则同时觉醒（`Awaken`），获得 MO 全部魔法功能（法力条/法术 gizmo/魔核阶位体系）；
5. 亲和槽通过**复用职业凭证物品**（`MMT_ClassToken`）解锁：右键使用消耗凭证 → +1 槽，类似职业凭证解锁职业阶位。

## 硬约束

- MMT 独立 mod，**不硬依赖 MO**：全部接入走软兼容（反射 + 公开 API + Harmony 手动挂点），MO 未安装时静默跳过、相关 UI/comp 隐藏；
- MO 未授权克隆代码/美术：只调公开 API，机制自行重写，**不复制 MO 贴图**（面板用 MMT 自建贴图，占位图先行）；
- XML PatchDef 不用于 MO 的 Def（MO 缺席会报错）——MO 侧零 XML 改动；
- defName `MMT_` 前缀；C# 注释/日志中文；
- 通用树 XML 是生成物，只能改 `tools/data/mmt_talent_tree_mapping.json` 后重跑 `tools/build_mmt_talent_trees.py`。

---

## 一、总体架构

新增一层反射桥 `ManaOdysseyBridge`（静态类，MO 缺席时 `Available=false`，全部 API 失败安全），三处接入点：

```
┌─ 天赋树（通用树 17 个亲和觉醒节点）── TalentTreeUtil.CanUnlock/Unlock ─┐
│                                                                        ├─► ManaOdysseyBridge ──► MO CompManaCore（反射）
├─ 自建窗口 Window_MagicPanel（历练树页签 + 亲和图鉴页签 + 委托按钮）───────┤        │
└─ 物品 comp CompManaSlotTune（职业凭证右键调谐槽位）──────────────────────┘        │
                                                                     └─► MO 公开窗口 Window_Grimoire / Window_MagicTree（委托打开，不重新实现画布）
```

- 无编译期依赖：`GenTypes.GetTypeInAnyAssembly` + `AccessTools` 成员缓存，模式沿用现有 `Source/MyModeTest/Patches/ManaOdysseyCompat.cs`；
- MO 未安装：gizmo/ITab 入口不显示，面板只余历练树页签，亲和节点 Locked 带说明，凭证 comp 静默；
- 不克隆 MO 贴图素材；徽章用 MMT 占位贴图 + 亲和颜色描边。

**MO 侧已核实命名空间**：`ManaOdyssey.Core.CompManaCore`、`ManaOdyssey.Core.Affinities`、`ManaOdyssey.AffinityVariantDef`、`ManaOdyssey.Hud.Window_Grimoire`、`ManaOdyssey.Hud.Window_MagicTree`。

**MO 基础亲和实为 17 个**（不是 18）：Primary 4（Fire/Water/Earth/Wind）、Secondary 7（Wood/Lightning/Cloud/Explosion/Metal/Ice/Blood）、Primordial 6（Light/Dark/Star/Time/Death/AntiMagic）。校验器内嵌此白名单。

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

- `TryInit` 分两级：核心成员任一缺失 → `Available=false` + `Log.Warning`（MO 版本变动兜底）；窗口 Open 缺失仅置 `UIAvailable=false`，面板对应按钮显示「MO 版本不兼容」占位。任一级失败都不影响 MMT 其他功能。
- 缓存（私有）：`coreType`；PropertyInfo/MethodInfo：`IsMage`、`Awaken(bool)`、`CanAttune(string)`、`Attune(string)`、`Steal(string)`、`AttuneRandom()`、`DevAddSlot()`、`Kind`(getter)、`IsAttuned(string)`、`AffinitySlots`、`AttunedCount`、`AttunedAffinities`、`Stage`、`SpellPoints`、`SyncTraits`；FieldInfo：`attuneKind`、`extraSlots`；静态：`Affinities.All`(getter)、`Affinities.Get(string)`、`Affinities.Label(string)`；窗口 `Open` 方法。

### 亲和元数据 DTO（不向 MMT 泄漏 MO Type）

```csharp
public struct AffinityMeta { public string key; public string label; public string kind; public Color color; public string parent; }
public static IReadOnlyList<AffinityMeta> AllAffinities();   // Affinities.All 反射遍历 + Label(key) 反射静态调用
public static List<string> DivergentsOf(string baseKey);     // All 中 parent==baseKey 的分歧亲和 key
```

### comp 读取（pawn 维，内部 `pawn.TryGetComp` 反射等价物）

```csharp
public static bool TryGetCore(Pawn pawn, out object core);
public static bool IsMage(Pawn pawn);
public static int AffinitySlots(Pawn pawn);
public static int AttunedCount(Pawn pawn);
public static bool IsAttuned(Pawn pawn, string key);
public static int ExtraSlots(Pawn pawn);        // 反射读 extraSlots（MO 序列化字段 moExtraSlots，读档安全）
public static int Stage(Pawn pawn);
public static int SpellPoints(Pawn pawn);
public static List<string> AttunedAffinities(Pawn pawn);
```

### 行为 API

```csharp
public const int MaxExtraSlots = 3;
public static bool GrantAffinity(Pawn pawn, string affinityKey, out string failReason);
public static bool AddSlot(Pawn pawn, out string failReason);   // extraSlots<MaxExtraSlots → DevAddSlot
public static string AttuneRandomFree(Pawn pawn);               // 面板空槽 RNG（调 MO AttuneRandom），返回抽中的 key 或 null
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
7. **分歧随机**：`DivergentsOf(key)` 非空则 `Rand.TryRandomElement` 取一 → `Steal(variantKey)`（不占槽、入 MO `stolen` 列表，序列化 `moStolen` 读档安全；`Steal` 自身查 `IsAttuned` 幂等）；无分歧则跳过。命中发消息「变异觉醒：{label}」；
8. 主消息 `PositiveEvent` + 音效反馈（MMT 既有先例）。

---

## 三、天赋树亲和觉醒节点

### 3.1 `Source/MyModeTest/Progression/TalentTreeDef.cs`（修改）

- `TalentNodeRecord` 新增字段：`public string moAffinity;`（MO 亲和 key）。**不新增 `TalentNodeType` 枚举**——节点保持 `Notable` 类型，复用现有图标/着色/尺寸体系，XML 与生成器无需枚举扩展，仅以 `moAffinity` 非空判定。
- `TalentTreeUtil.CanUnlock` 在 ClassUnlock 互斥段之后插入门禁段（`moAffinity` 非空时）：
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
- **已知限制**：`RefundAll` 洗点不退 MO 侧亲和（MO 无安全单亲和移除 API，仅 `DevResetAttunement` 全清）。设计注明：亲和节点洗点仅返还天赋点，MO 亲和保留。

### 3.2 `tools/data/mmt_talent_tree_mapping.json`（人工维护点）

generalTree.nodes 新增 1 入口 + 17 亲和节点：

| 节点 | nodeId | 类型 | cost | 说明 |
|---|---|---|---|---|
| 入口 | `G_MO0`「奥术启蒙」 | Minor | 1 | effects 占位 `PsychicSensitivity ×1.03`（保持生成器「effects 或 perk 二选一」校验不破）；坐标 (0,-7)，连线 `G_Start~G_MO0` |
| Primary ×4 | `G_MO_Fire/Water/Earth/Wind` | Notable | 2 | `moAffinity` 对应 key，无 effects/perk |
| Secondary ×7 | `G_MO_Wood/Lightning/Cloud/Explosion/Metal/Ice/Blood` | Notable | 3 | 同上 |
| Primordial ×6 | `G_MO_Light/Dark/Star/Time/Death/AntiMagic` | Notable | 4 | 同上 |

- cost 按 MO 稀有度阶梯（Primordial 最贵，高于 ClassUnlock 的 3 点体现稀缺）；
- 布局：现有生存支（y≈-2..-5）下方扇形展开——Primary 4 个 y=-8.2（x=-5.4,-3,-0.6,1.8）；Secondary 7 个 y=-9.6（x=-6.6..4.2 步长 1.8）；Primordial 6 个 y=-11（x=-5.4..4.2 步长 1.9）。connections：`G_MO0~G_MO_xxx` 各 1 条共 17 条，全部直连入口，横向不互连；
- 图标：复用 Isekai 授权集 `UI/TalentTree/Icons/*` 元素类图标，缺图色块兜底；MO 贴图一律不用。

### 3.3 `tools/build_mmt_talent_trees.py`（修改）

- `build_general`：透传 `moAffinity` 字段进 node dict；校验规则放宽为「perk / effects / moAffinity **至多其一**」（原为 perk/effects 二选一）；
- `emit_node`：输出 `<moAffinity>Fire</moAffinity>`（DirectXmlToObject 按字段名自动映射，C# 侧零解析代码）；
- 重跑生成器（含 `--check` 幂等校验）更新生成物 `1.7/Defs/TalentDefs/MMT_Talents_General.xml`（勿手改）。

---

## 四、窗口设计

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
    // TabRecord 页签：
    // [0] 历练树：TalentTreePanel 实例 .Draw(rect)
    // [1] 亲和图鉴：仅 Bridge.Available 时显示（MO 缺席隐藏，只余历练树页签）
}
```

**亲和图鉴页签（DrawGrimoireTab）**：

- 顶部状态条：法师与否、槽位 `AttunedCount/AffinitySlots`（含 extraSlots 标注）、Stage、SpellPoints——全部走 Bridge；
- 徽章网格 64px：17 基础亲和按 Primary/Secondary/Primordial 分组排列带分组标签；徽章 = MMT 占位贴图（`1.7/Textures/UI/MagicPanel/` 新目录，rw-texture-design 流程后补，先色块兜底）+ `AffinityMeta.color` 描边着色；状态着色复用 Locked/Available/Unlocked 三态语义。分歧徽章作母系徽章下方小徽章行（`DivergentsOf` 实时查）；
- 空槽区：`AffinitySlots-AttunedCount` 个空槽图标，点击 → `Bridge.AttuneRandomFree(pawn)`（保留 MO 原生 RNG 功能），成功消息+刷新；
- 已调和徽章点击 → 详情浮层（label/kind/父系）+ 按钮「打开魔法树」→ `Bridge.OpenMagicTree(pawn, key)`（`core.Notify_TreeOpened` 由 MO 自理）；未解锁基础亲和点击 → 提示「通过天赋树『亲和觉醒』节点定向解锁」——**定向入口只走树节点**，绕过 RNG 是树节点特权；
- 页签顶部按钮「打开魔法图鉴」→ `Bridge.OpenGrimoire(pawn)`（委托 MO 完整图鉴，零克隆）。

### 4.3 打开入口（`Source/MyModeTest/Progression/PawnProgress.cs` 修改）

- `CompPawnProgress.CompGetGizmosExtra` 增加第二个 `Command_Action`「魔法面板」（条件：`ManaOdysseyBridge.Available`，不套用 talentPoints>0），action `Find.WindowStack.Add(new Window_MagicPanel(Pawn))`；
- `ITab_Pawn_Progress.FillTab` 增加按钮「打开魔法面板」（同条件）。

---

## 五、凭证槽位调谐 `Source/MyModeTest/Progression/ManaSlotTune.cs`（新建）

```csharp
public class CompProperties_ManaSlotTune : CompProperties
{
    public int maxExtraSlots = 3;
    public CompProperties_ManaSlotTune() { compClass = typeof(CompManaSlotTune); }
}
public class CompManaSlotTune : ThingComp
{
    // 右键 FloatMenu 优先（贴合「右键使用」，API 同 CompClassMentor.CompFloatMenuOptions 模式）：
    public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
    // 条件：Bridge.Available && selPawn 玩家殖民者 && 凭证在背包（PawnClassUtil.CountInInventory 复用）
    //        && Bridge.ExtraSlots(selPawn) < Props.maxExtraSlots
    // action：PawnClassUtil.ConsumeFromInventory(selPawn, MMT_ClassToken, 1)
    //         → Bridge.AddSlot(selPawn, out fail)（内部 DevAddSlot，extraSlots++）
    //         → 消息「亲和槽调谐完成（槽位 X→Y）」；先计数后消耗，失败不扣

    // Gizmo 兜底（物品被选中时显示）：
    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    // Bridge 缺席 / 达上限 yield break（MO 缺席静默）
}
```

### XML 改动：`1.7/Defs/ThingDefs_Items/MMT_Items_ClassToken.xml`

`MMT_ClassToken` ThingDef 增加：

```xml
<comps>
  <li Class="MyModeTest.CompProperties_ManaSlotTune">
    <maxExtraSlots>3</maxExtraSlots>
  </li>
</comps>
```

description 可追加一句调谐用途说明；`orderedTakeGroup MMT_ClassRitual(max 25)` 不变。

---

## 六、校验套件 `tools/validate/mana_bridge.py`（新建）

注册 `SUITES = {"mana_bridge": validate_mana_bridge}`，由 `tools/validate_new.py` 聚合：

1. `MMT_Items_ClassToken.xml` 含 `CompProperties_ManaSlotTune` 且 maxExtraSlots ≤ 5；
2. mapping JSON 中 `moAffinity` 节点：key 全在 17 个 MO 基础亲和白名单内（校验器内嵌，MO 非本仓库依赖故硬编码）；不与 perk/effects 共存；nodeId 前缀 `G_MO_`；cost 在 2..4；
3. 生成物 `MMT_Talents_General.xml` 的 `<moAffinity>` 标签集合与 mapping 一致（`build_mmt_talent_trees.py --check` 亦覆盖）；
4. 连线完整性：`G_MO0` 存在且 17 个亲和节点均有邻接线。

---

## 七、分阶段实施

### P0（功能闭环）

1. `ManaOdysseyBridge.cs` + `MyModeTestMod.cs` 构造函数 `PatchAll()` 后、`ManaOdysseyCompat.TryPatch(harmony)` 旁加 `ManaOdysseyBridge.TryInit()`；
2. 天赋树三件套：`TalentTreeDef.cs`（moAffinity 字段 + CanUnlock/Unlock 分支）、mapping JSON 18 节点、`build_mmt_talent_trees.py` 透传与校验放宽 → 重跑生成器（含 `--check`）；
3. `TalentTreePanel` 抽取（零行为变化重构）+ `MagicPanelWindow.cs`（两页签 + 委托按钮）+ 打开入口（gizmo + ITab 按钮）；
4. `ManaSlotTune.cs` + ClassToken XML comps；
5. `tools/validate/mana_bridge.py`；
6. 构建与同步：`dotnet build` → grep DLL 确认 `ManaOdysseyBridge`/`Window_MagicPanel`/`CompManaSlotTune`/`TalentTreePanel` 四个新类 → 同步到 `D:\SteamLibrary\steamapps\common\RimWorld\Mods\rw`。

### P1（打磨）

1. MMT 自建亲和徽章贴图（`1.7/Textures/UI/MagicPanel/`，rw-texture-design 技能出图 + 贴图提示词文档）；
2. 分歧觉醒消息视觉强化（Mote/音效差异化）；
3. 面板槽位 X/Y 动态刷新与 MO `ITab_ManaCore` 交叉一致性核对；
4. Debug 动作补全：「发放亲和槽（选中者）」「觉醒全部亲和（选中者）」挂 `TalentTreeDebugActions` 同款目录。

---

## 八、风险与兜底

| 风险 | 兜底 |
|---|---|
| MO 更新改签名 | TryInit 两级降级（核心/UI 独立标志），缺失成员 Log.Warning 跳过，MMT 不崩 |
| MO 未安装 | gizmo/ITab 入口不显示；面板只余历练树页签；树节点 Locked 带说明；ClassToken comp 静默 |
| Awaken 后 Kind roll 成 Unattuned（0 槽无法 Attune） | GrantAffinity 先触发 Kind getter 再反射写 attuneKind=1 + SyncTraits 刷新 |
| 旧档兼容 | 反射写的 attuneKind/extraSlots/stolen 全是 MO 自身序列化字段（moAttuneKind/moExtraSlots/moStolen），读档安全 |
| 洗点不退 MO 亲和 | 设计注明：MO 无安全移除 API，亲和节点洗点仅返点 |
| 分歧重复解锁 | Steal 内部 IsAttuned 检查幂等 |
| 槽位滥用 | Bridge.MaxExtraSlots=3 + comp XML maxExtraSlots 上限双保险 |
| 定向解锁绕过 MO RNG 破坏平衡 | 定向入口只走天赋树节点（cost 按稀有度 2/3/4 点），面板空槽仍保留 MO 原生 RNG |
