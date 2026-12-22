# MMT × GUILD FACTION ADD-ON 公会委托板联动设计

## 目标与定位

`GUILD FACTION ADD-ON - Isekai RPG Leveling`（`Poupun.GuildFactionAddon`，Workshop `3718568958`）提供世界派系「冒险者公会」与每日公会委托板：每天刷新 5 条狩猎/悬赏/远征/突袭条目，玩家打开委托板点 Accept 才由 `IncidentWorker_IsekaiHunt.CreateHuntQuest` 正式发单。

本联动把 MMT 的公会狩猎/远征/Boss 委托系统注入该委托板：

- 每日刷新（`RollDailyEntries` 成功）后，在原生 5 条之后追加 **MMT 委托行**（默认 3 条，可在 MMT 设置调 1–5 条）。
- 列表阶段**只展示、不生成**：不刷怪、不建世界站点、不发信；玩家点击某行 Accept 时才调用 `GameComponent_GuildQuests.CreateMmtHunt` 正式发单（立即接取进任务面板、发信并开始期限计时，与 MMT 既有委托口径一致）。
- 接取并完成后额外发放**公会好感**（F–E +3 / D–C +5 / B–A +8 / S–SS +12 / SSS +15，与扩展原生好感表一致）。

## 软依赖与挂载方式

- **软依赖**：不加入 `About.xml` `<modDependencies>`，不在 csproj 引用 `GuildFactionAddon.dll`。仅在 `loadAfter` 添加 `Poupun.GuildFactionAddon`（保证同时安装时对方程序集先加载；未安装时原版忽略该项）。
- 桥文件 `Source/MyModeTest/Quests/GuildBoardQuestBridge.cs` 全部通过 `AccessTools.TypeByName` + 反射字段/方法 + `harmony.Patch(...)` 挂接，入口为 `MyModeTestMod` 构造函数中 `GuildBoardQuestBridge.TryPatch(harmony)`（位于 `PatchAll()` 之后）。扩展缺席或内部 API 变动导致符号解析失败时，静默不挂任何补丁。

## 接缝明细（4 个补丁）

| 目标 | 补丁类型 | 行为 |
| --- | --- | --- |
| `GuildQuestBoardWorldComponent.RollDailyEntries()`（private bool） | Postfix（`object __instance, bool __result`） | `__result == false`、联动或 `TalentQuestsEnabled` 关闭、无家园图、公会缺失/敌对时跳过；否则按家园图 EDL 位阶上限加权掷段位、预掷目标怪（S 级以上走 `PickBossHuntTargets` Boss 池），构造 `GuildQuestBoardEntry` 追加进 `entries` 并写入 `boardRecords` |
| `GuildQuestBoardEntry.QuestKindLabel` getter | Postfix | MMT 行返回 `MMT 狩猎` / `MMT 远征讨伐` / `MMT Boss讨伐`（组合行标题如 `MMT Boss讨伐 — S-Rank <怪名>`） |
| `GuildQuestBoardEntry.ShortDescription` getter | Postfix | 返回中文目标说明 + 真实 MMT 报酬（历练 XP、白银、能量结晶、职业凭证、好感）与期限 |
| `Dialog_GuildQuestBoard.AcceptEntry(GuildQuestBoardEntry)`（private static） | Prefix（`object entry`） | 非 MMT 条目 `return true` 放行；MMT 条目校验设置、公会非敌对、有殖民者在家园图后调 `CreateMmtHunt(map, rec.rank, rec.kindDefName, fromBoard: true)`，成功后移除该行与对应记录并 `return false` |

原扩展这些目标方法均带 `[MethodImpl(MethodImplOptions.NoInlining)]`，不会遭遇 JIT 内联跳过补丁问题；滚动条与行绘制由扩展原生支持任意行数。

## 存档与一对一配对

`GuildQuestBoardEntry` 仅深序列化 `rank`、`pawnKindDefName`、`xpReward`、`silverReward`、`isBounty` 五个普通字段，无法写入自定义类型标记。处理方式：

- `GameComponent_GuildQuests.boardRecords`（`List<MmtGuildBoardRecord>`，`LookMode.Deep`）存档记录每条 MMT 扩展参数（rank、mode、kindDefName、xp、silver、crystal、token）。
- 运行时缓存 `entry 实例引用 → record`；未命中时遍历当前 `board.Entries` 行序，为每行匹配尚未被其它行认领的指纹记录并缓存。指纹为 `rankName|kindDefName|round(silver)|round(xp)`，即使两条完全同值也能一一对应，读档后亦不串单。
- 接取成功移除该 `record` 及其缓存项；`RollDailyEntries` 成功重掷时（原版清空整板）同步清空旧 `boardRecords` 与缓存。

## 与 MMT 原委托池的协调

- 设置开关 `guildBoardIntegrationEnabled`（默认开，需 `talentQuestsEnabled` 同时开启才实际注入/发单）+ `guildBoardMmtCount`（1–5，默认 3）。
- `PauseAutoOffer`（扩展已挂载补丁且 `guildBoardIntegrationEnabled` 开）时，`GameComponent_GuildQuests.GameComponentTick` 暂停按间隔 `TryOfferQuest()` 自动发新单，同时把 `lastQuestTick` 推至当前时刻（防止中途关闭联动后一次性追发囤积委托）。
- `hunt.CheckCompletion()` 与站点清理移到 `TalentQuestsEnabled` 早退判断**之前**：即使中途关掉总开关，已接取的 MMT 狩猎委托仍能正常结算奖励/超时。
- 晋升委托（`OfferPromotionQuest`）与 `UnifiedQuestBridge` 对 Isekai 原生排期的抑制均保持原有 `TalentQuestsEnabled` 口径不变。
- `QuestPart_MMTHunt` 新增可存档字段 `presetKindDefName`（预掷目标怪，接取生成与板上展示一致）与 `fromGuildBoard`（成功完成时调 `GrantBoardGoodwill`）。

## 边界

- 招募决斗、英雄造访为特殊剧情事件，不纳入注入；按用户确认不做「接取原生条目时额外附带发单」。
- 若同时安装 `Isekai Creatures`（其亦向公会板注入 2–5 条模板任务），两边条目叠加显示，各自 Prefix 只拦截自家指纹记录，互不抢单。
