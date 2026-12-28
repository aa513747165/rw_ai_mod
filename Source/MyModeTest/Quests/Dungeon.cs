using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace MyModeTest
{
    /// <summary>
    /// 副本分档奖励条目（mmt-dungeon-design.md §3.1）：XML 显式字段 + minTier/maxTier 档位门控。
    /// defName 走字符串惰性解析（GetNamedSilentFail），缺失静默跳过——其它 mod 可 XPath 追加自己的条目。
    /// </summary>
    public class DungeonRewardEntry
    {
        /// <summary>奖励物品 defName（惰性解析，缺失静默跳过）。</summary>
        public string thingDefName;

        /// <summary>数量区间。</summary>
        public IntRange countRange = new IntRange(1, 1);

        /// <summary>出现的最低档位（1-5）。</summary>
        public int minTier = 1;

        /// <summary>出现的最高档位（默认 5：不写则叠加延伸到最高档）。</summary>
        public int maxTier = 5;

        private ThingDef resolved;
        private bool searched;

        /// <summary>惰性解析 ThingDef（缺失返回 null，不报错）。</summary>
        public ThingDef ThingDef
        {
            get
            {
                if (!searched)
                {
                    searched = true;
                    if (!thingDefName.NullOrEmpty())
                        resolved = DefDatabase<ThingDef>.GetNamedSilentFail(thingDefName);
                }
                return resolved;
            }
        }

        /// <summary>该条目是否在指定档位出现。</summary>
        public bool AvailableAt(int tier)
        {
            return tier >= minTier && tier <= maxTier && ThingDef != null;
        }
    }

    /// <summary>装备箱类别。</summary>
    public enum DungeonGearKind
    {
        /// <summary>武器/防具各半随机。</summary>
        Any,
        Weapon,
        Apparel,
    }

    /// <summary>副本装备箱条目：按档位掷随机强化/附魔装备（LootRoll），品质地板随档位（§3.2）。</summary>
    public class DungeonGearEntry
    {
        public IntRange count = new IntRange(1, 1);
        public int minTier = 1;
        public int maxTier = 5;
        public DungeonGearKind kind = DungeonGearKind.Any;

        public bool AvailableAt(int tier)
        {
            return tier >= minTier && tier <= maxTier;
        }
    }

    /// <summary>布局建筑加权条目（defName 字符串 + 权重；惰性解析静默回退）。</summary>
    public class DungeonWeightedThing
    {
        public string defName;
        public float weight = 1f;
    }

    /// <summary>
    /// 副本布局参数（SitePartDef 的 DefModExtension，mmt-dungeon-design.md §4.2）：
    /// 全部 def 引用为字符串惰性解析、缺失静默跳过；默认清单只用原版 def，其它 mod 可 XPath 追加。
    /// 宿主为 mod 派系时墙体材质与炮塔由派系自适应机制优先推导，本表仅兜底。
    /// </summary>
    public class DungeonLayoutExtension : DefModExtension
    {
        /// <summary>外墙（默认原版 Wall）。</summary>
        public string wallDefName = "Wall";

        /// <summary>外墙/掩体材质（默认空 → 守卫装备采样 → GenStuff 默认）。</summary>
        public string wallStuffDefName;

        /// <summary>库房门（默认原版 Door）。</summary>
        public string doorDefName = "Door";

        /// <summary>掩体列表（默认 Sandbags，可多项加权）。</summary>
        public List<DungeonWeightedThing> coverDefs;

        /// <summary>炮塔白名单（兜底/人工追加用，默认空；优先级低于派系自适应扫描）。</summary>
        public List<string> turretDefs;

        /// <summary>照明列表（默认 TorchLamp）。</summary>
        public List<DungeonWeightedThing> lightDefs;

        /// <summary>外墙半径（中心到墙的格数）区间。</summary>
        public IntRange wallRadiusRange = new IntRange(13, 17);

        /// <summary>奖励库房内半径区间（1 = 3×3 内部）。</summary>
        public IntRange vaultRadiusRange = new IntRange(1, 2);

        /// <summary>守卫哨位数量区间。</summary>
        public IntRange postCountRange = new IntRange(2, 4);

        /// <summary>外墙入口数量区间。</summary>
        public IntRange entranceCountRange = new IntRange(1, 2);

        /// <summary>Boss 白名单（XML 登记、惰性解析、缺失静默跳过；其它 mod 可 XPath 追加）。
        /// 后继新增 MMT Boss（如远古守卫者）在此登记即入池参选（§4.7）。</summary>
        public List<string> bossPawnKindDefNames;

        /// <summary>Boss 预算占据点威胁点的比例（0 = 无 Boss 巢位）。Boss 池按预算选取，预算允许可出多只。</summary>
        public float bossBudgetFraction;

        /// <summary>Boss 数量上限区间（实际只数受预算约束）。</summary>
        public IntRange bossCountRange = new IntRange(1, 3);

        /// <summary>是否有 Boss 巢位（有则库房偏移、中央留开阔巢区）。</summary>
        public bool HasBossNest
        {
            get { return bossBudgetFraction > 0f; }
        }

        // —— 城市废墟（Ancient urban ruins 软依赖）地图替换参数 ——
        /// <summary>是否允许本据点类型抽用 AUR 城市废墟布局（并在玩家未另选普通蓝图时替换程序化布局）。</summary>
        public bool useUrbanRuinsMap;

        /// <summary>城市废墟布局四边离地图边缘的最小边距（格）。</summary>
        public int urbanRuinsMargin = 8;

        /// <summary>额外剥离的建筑 thingClass FullName 列表（跨层传送/物料电梯基类已内置剥离）。</summary>
        public List<string> urbanRuinsExcludedClassNames;

        /// <summary>额外剥离的 ThingDef defName 列表。</summary>
        public List<string> urbanRuinsExcludedThingDefs;

        /// <summary>跳过的物件 defName 前缀（污垢/垃圾等，如 Filth_、AM_Filth）。</summary>
        public List<string> urbanRuinsSkipThingPrefixes;

        /// <summary>跨层入口传送门剥离后的原位装饰替换 defName（默认 AUR 封死楼梯 AM_BlockedStairs，缺失则不生成）。</summary>
        public string urbanRuinsPortalReplacementDefName;

        public ThingDef ResolveWallDef()
        {
            return DefDatabase<ThingDef>.GetNamedSilentFail(wallDefName ?? "Wall") ?? ThingDefOf.Wall;
        }

        public ThingDef ResolveDoorDef()
        {
            return DefDatabase<ThingDef>.GetNamedSilentFail(doorDefName ?? "Door");
        }

        public ThingDef ResolveWallStuff(ThingDef wallDef)
        {
            ThingDef stuff = wallStuffDefName.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(wallStuffDefName);
            if (stuff == null && wallDef != null && wallDef.MadeFromStuff)
                stuff = GenStuff.DefaultStuffFor(wallDef);
            return stuff;
        }

        /// <summary>从加权列表随机抽一个可解析的 ThingDef（全部缺失返回 null）。</summary>
        public ThingDef ResolveWeighted(List<DungeonWeightedThing> list)
        {
            if (list.NullOrEmpty())
                return null;
            List<Pair<ThingDef, float>> valid = new List<Pair<ThingDef, float>>();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null || list[i].defName.NullOrEmpty() || list[i].weight <= 0f)
                    continue;
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(list[i].defName);
                if (d != null)
                    valid.Add(new Pair<ThingDef, float>(d, list[i].weight));
            }
            if (valid.Count == 0)
                return null;
            return valid.RandomElementByWeight(p => p.Second).First;
        }
    }

    /// <summary>
    /// 副本据点生成（mmt-dungeon-design.md §1-§4）：派系选取（跨 Mod 敌对派系自动兼容）+
    /// 威胁点公式 + 世界据点创建。扫描仪与未来任务链共用入口；全部回退静默。
    /// </summary>
    public static class DungeonSiteGen
    {
        /// <summary>守卫小队预算占非 Boss 份额的相对比例（§2.2，蓝图路径与工事合并为 1.0）。</summary>
        public const float GuardBudgetFraction = 0.7f;

        /// <summary>防御工事预算占比（非 Boss 份额内部相对比例，§2.2）。</summary>
        public const float FortBudgetFraction = 0.3f;

        /// <summary>副本总预算点上限（原版 10000 威胁点 × SSS 位阶系数 2.0 = 20000 上限）。</summary>
        public const float MaxSiteThreatPoints = 20000f;

        /// <summary>Boss 名义预算占站点总预算 T 的上限比例（防高 bossBudgetFactor 叠加挤空守卫/工事）。</summary>
        public const float MaxBossBudgetShareOfT = 0.6f;

        /// <summary>据点过期时间（30 天，沿用探索据点规则）。</summary>
        public const int SiteTimeoutTicks = 30 * 60000;

        /// <summary>原版机械集群 SitePart（Royalty 内容，惰性解析；未装 Royalty 时为 null，据点退化为无守卫）。</summary>
        private static SitePartDef mechClusterPart;
        private static bool mechClusterSearched;

        public static SitePartDef MechClusterPart
        {
            get
            {
                if (!mechClusterSearched)
                {
                    mechClusterSearched = true;
                    mechClusterPart = DefDatabase<SitePartDef>.GetNamedSilentFail("MechCluster");
                }
                return mechClusterPart;
            }
        }

        /// <summary>Boss 巢穴 SitePart defName（档位地板判定用；与 RpgQuestChain/扫描池引用同源字符串）。</summary>
        public const string BossLairPartDefName = "MMT_SitePart_BossLair";

        /// <summary>Boss 巢穴奖励档位地板（锁定 III 档构成，mmt-dungeon-design.md §3.2）。</summary>
        public const int BossLairTierFloor = 3;

        /// <summary>副本基础威胁点（§4.1 统一口径：直接取原版威胁点 StorytellerUtility.DefaultThreatPointsNow——
        /// 已含财富/人口曲线、游戏难度 threatScale、适应度因子、定居天数曲线与原版 10000 上限，
        /// 并经 RaidThreatScaling postfix × EDL 位阶系数；不再自建 clamp(财富/100, 800~5000) 基底，
        /// 与殖民地袭击完全同一来源）。</summary>
        public static float BaseThreatPoints(Map homeMap)
        {
            return StorytellerUtility.DefaultThreatPointsNow(homeMap);
        }

        private static Faction lastHostFaction;

        /// <summary>
        /// 选取据点宿主派系：面向全部敌对敌人派系随机 Roll（人类、机械、虫族、魔物及 mod 自定义怪物派系均可），
        /// 不限定 humanlikeFaction；不按原版袭击点数曲线筛权重（防低预算时权重全挤到机械族/单一方派系）。
        /// 要求对玩家敌对、带可用 PawnGroupMaker 选项，支持 dungeonFactionBlacklist 过滤；尽量沿用上次的同派系（60% 沿用，否则另抽）。
        /// 枚举为空返回 null（调用方回退机械集群守卫）。
        /// </summary>
        public static Faction PickHostFaction(float guardPoints)
        {
            List<Faction> strictPool = new List<Faction>();
            List<Faction> loosePool = new List<Faction>();
            foreach (Faction f in Find.FactionManager.AllFactions)
            {
                if (f == null || f.def == null || f == Faction.OfPlayer || f.temporary || f.defeated)
                    continue;
                if (MMTSettings.DungeonFactionBlacklisted(f.def.defName))
                    continue;
                if (!f.HostileTo(Faction.OfPlayer))
                    continue;
                if (f.def.pawnGroupMakers == null
                    || !f.def.pawnGroupMakers.Any(m => m != null && m.options != null && m.options.Count > 0))
                    continue;
                loosePool.Add(f);
                if (HasMakerUsableAtBudget(f, guardPoints))
                    strictPool.Add(f);
            }
            // 严格预算下无可抽组 maker 时回退到「有非空 options 即可」的宽松池（避免全落空退化成纯机械集群）
            List<Faction> pool = strictPool.Count > 0 ? strictPool : loosePool;
            if (pool.Count == 0)
                return null;
            if (lastHostFaction != null && pool.Contains(lastHostFaction) && Rand.Chance(0.6f))
                return lastHostFaction;
            Faction pick = pool.RandomElement();
            lastHostFaction = pick;
            return pick;
        }

        private static bool HasMakerUsableAtBudget(Faction faction, float guardPoints)
        {
            foreach (PawnGroupMaker pgm in faction.def.pawnGroupMakers)
            {
                if (!IsNormalCombatMaker(pgm) || !HasValidFighterOption(faction, pgm))
                    continue;
                PlanetTile tile = Find.AnyPlayerHomeMap != null ? Find.AnyPlayerHomeMap.Tile : PlanetTile.Invalid;
                float budget = ComputeMakerBudget(pgm, faction, guardPoints, tile);
                PawnGroupMakerParms parms = MakeGuardGroupParms(faction, budget, pgm.kindDef, tile);
                if (CanMakerGenerate(pgm, parms))
                    return true;
            }
            return false;
        }

        /// <summary>普通战斗抽组 maker：kindDef.Worker 为原版 PawnGroupKindWorker_Normal 且 kindDef 为 Combat/Settlement。</summary>
        public static bool IsNormalCombatMaker(PawnGroupMaker pgm)
        {
            if (pgm == null || pgm.kindDef == null || !(pgm.kindDef.Worker is PawnGroupKindWorker_Normal))
                return false;
            return pgm.kindDef == PawnGroupKindDefOf.Combat || pgm.kindDef == PawnGroupKindDefOf.Settlement
                || pgm.kindDef.defName == "Combat" || pgm.kindDef.defName == "Settlement";
        }

        /// <summary>maker.options 中至少有一个可选战斗单位（isFighter、权重>0、派系可兼容）。</summary>
        public static bool HasValidFighterOption(Faction faction, PawnGroupMaker pgm)
        {
            if (faction == null || pgm?.options == null)
                return false;
            for (int i = 0; i < pgm.options.Count; i++)
            {
                PawnGenOption o = pgm.options[i];
                if (o?.kind != null && o.kind.isFighter && o.selectionWeight > 0f
                    && o.kind.combatPower > 0f && !float.IsInfinity(o.kind.combatPower)
                    && BossPool.FactionSupportsKind(faction, o.kind))
                    return true;
            }
            return false;
        }

        public static PawnGroupMakerParms MakeGuardGroupParms(Faction faction, float points,
            PawnGroupKindDef groupKind, PlanetTile tile)
        {
            return new PawnGroupMakerParms
            {
                groupKind = groupKind,
                tile = tile,
                faction = faction,
                points = points,
                inhabitants = true,
                generateFightersOnly = true,
                seed = Rand.Int,
            };
        }

        /// <summary>
        /// 单个 maker 的守卫预算：尊重最小生成点数但严格封顶在 [points, 1.15×points]，再受 maxTotalPoints 约束；
        /// 取消旧的 500 固定下限，过滤 NaN/Infinity/float.MaxValue 膨胀。
        /// </summary>
        public static float ComputeMakerBudget(PawnGroupMaker pgm, Faction faction, float points, PlanetTile tile)
        {
            float safePoints = SanitizeBudget(points);
            PawnGroupMakerParms probe = MakeGuardGroupParms(faction, safePoints, pgm.kindDef, tile);
            float minPts;
            try { minPts = pgm.MinPointsToGenerateAnything(faction.def, probe); }
            catch { minPts = 0f; }
            if (float.IsNaN(minPts) || float.IsInfinity(minPts) || minPts < 0f)
                minPts = 0f;
            float budget = Mathf.Max(safePoints, Mathf.Min(minPts, safePoints * 1.15f));
            if (pgm.maxTotalPoints > 0f && !float.IsNaN(pgm.maxTotalPoints))
                budget = Mathf.Min(budget, pgm.maxTotalPoints);
            return Mathf.Max(0f, budget);
        }

        public static bool CanMakerGenerate(PawnGroupMaker pgm, PawnGroupMakerParms parms)
        {
            try { return pgm.CanGenerateFrom(parms); }
            catch { return false; }
        }

        public static float SanitizeBudget(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? 0f : value;
        }

        /// <summary>
        /// 站点总预算 T 的三方拆分（守卫 + 工事 + Boss = T，T ≤ MaxSiteThreatPoints）：
        /// 平滑系数 smoothBbf = 0.5 + 0.5×bossBudgetFactor（消除在已含 threatFactor 的 T 上再重折半的双重低折），
        /// 份额预算 = T × Clamp(bossBudgetFraction × smoothBbf, 0, MaxBossBudgetShareOfT)；
        /// 与位阶最低 Boss 预算 bossMinBudget 取大后，整体仍封顶 MaxBossBudgetShareOfT（守卫/工事至少保留 40% nonBoss），
        /// 差额全部由守卫/工事预算让出（总预算不额外膨胀）。蓝图/AUR 图自带工事不走 BuildPosts，工事份额并入守卫。
        /// </summary>
        public static void ComputeBudgetSplit(DungeonLayoutExtension layout, float threatPoints, int snapshotTier,
            bool usesBlueprint, out float guardBudget, out float fortBudget, out float bossBudget)
        {
            float t = Mathf.Min(SanitizeBudget(threatPoints), MaxSiteThreatPoints);
            MMT_ProgressionTierDef tier = ProgressionProfile.TierByIndex(snapshotTier);
            float bbf = tier != null ? SanitizeBudget(tier.bossBudgetFactor) : 0f;
            float frac = layout != null ? layout.bossBudgetFraction : 0f;
            if (float.IsNaN(frac) || float.IsInfinity(frac))
                frac = 0f;
            if (layout != null && layout.HasBossNest && bbf > 0f && t > 0f)
            {
                float smoothBbf = 0.5f + 0.5f * bbf;
                float shareBudget = t * Mathf.Clamp(frac * smoothBbf, 0f, MaxBossBudgetShareOfT);
                float minBoss = SanitizeBudget(tier.bossMinBudget);
                bossBudget = Mathf.Min(t * MaxBossBudgetShareOfT, Mathf.Max(shareBudget, minBoss));
            }
            else
            {
                bossBudget = 0f;
            }
            float nonBoss = Mathf.Max(0f, t - bossBudget);
            if (usesBlueprint)
            {
                guardBudget = nonBoss;
                fortBudget = 0f;
            }
            else
            {
                guardBudget = nonBoss * GuardBudgetFraction;
                fortBudget = nonBoss * FortBudgetFraction;
            }
        }

        /// <summary>找非水非占领的据点世界格（距家 6-30 格）。</summary>
        private static bool TryFindTile(Map homeMap, out PlanetTile tile)
        {
            tile = PlanetTile.Invalid;
            PlanetTile homeTile = homeMap.Tile;
            if (!homeTile.Valid)
                return false;
            return TileFinder.TryFindNewSiteTile(out tile, homeTile, 6, 30, true,
                null, 0f, false, TileFinderMode.Random, false, false, null, null);
        }

        /// <summary>MakeSite + 命名 + 入世界 + 30 天过期。</summary>
        private static Site FinalizeSite(List<SitePartDefWithParams> parts, PlanetTile tile, Faction faction, string label)
        {
            Site site = SiteMaker.MakeSite(parts, tile, faction, true, null);
            if (site == null)
                return null;
            site.customLabel = label;
            Find.WorldObjects.Add(site);
            site.GetComponent<TimeoutComp>()?.StartTimeout(SiteTimeoutTicks);
            return site;
        }

        /// <summary>
        /// 生成副本据点（扫描仪/任务链共用）：threatPoints = Clamp(BaseThreatPoints(homeMap) × siteThreatFactor, 0, 20000)
        /// （BaseThreatPoints = DefaultThreatPointsNow 含 RaidThreatScaling 位阶 postfix，SSS 最高 10000×2.0=20000，
        /// 再乘据点类型系数后统一钳到 MaxSiteThreatPoints=20000，不再由扫描档位决定）；
        /// 档位与段位快照打包进 SitePartParams.randomValue（tier + 快照段位×100）带给 worker（存档安全，
        /// 旧档 randomValue 1~3 自动按无快照处理）；派系为空时按守卫预算回退机械集群守卫（§2.3）；仍为空则纯奖励点。
        /// </summary>
        public static Site GenerateDungeonSite(Map homeMap, SitePartDef partDef, int tier,
            float siteThreatFactor, string label)
        {
            if (homeMap == null || partDef == null)
                return null;
            if (!TryFindTile(homeMap, out PlanetTile tile))
                return null;
            // Boss 巢穴档位地板（设计锁定 III 档奖励构成；扫描池低概率出巢穴时 I/II 档按 III 档发奖，防空库）
            if (partDef.defName == BossLairPartDefName)
                tier = Mathf.Max(tier, BossLairTierFloor);
            int snapshotTier = ProgressionProfile.TierOf(homeMap).tierIndex;
            float baseThreat = SanitizeBudget(BaseThreatPoints(homeMap));
            float factor = SanitizeBudget(siteThreatFactor);
            float threatPoints = Mathf.Min(MaxSiteThreatPoints, Mathf.Max(0f, baseThreat * factor));
            DungeonLayoutExtension layout = partDef.GetModExtension<DungeonLayoutExtension>();
            ComputeBudgetSplit(layout, threatPoints, snapshotTier, false,
                out float guardBudget, out _, out _);
            Faction faction = PickHostFaction(guardBudget);
            List<SitePartDefWithParams> parts = new List<SitePartDefWithParams>
            {
                new SitePartDefWithParams(partDef, new SitePartParams
                {
                    randomValue = PackRandomValue(tier, snapshotTier),
                    threatPoints = threatPoints,
                }),
            };
            if (faction == null && guardBudget > 0f && MechClusterPart != null)
            {
                // 回退链（§2.3）：敌对派系枚举为空 → 原版机械集群守卫（预算严格用守卫预算，覆盖原版 750 下限）
                SitePartParams mcp = MechClusterPart.Worker.GenerateDefaultParams(guardBudget, tile, null);
                mcp.threatPoints = guardBudget;
                parts.Add(new SitePartDefWithParams(MechClusterPart, mcp));
            }
            return FinalizeSite(parts, tile, faction, label);
        }

        /// <summary>档位 + 段位快照打包（§4.3）：randomValue = tier(1~5) + 快照段位×100。
        /// 快照在站点创建时取殖民地 EDL 段位——中途增援/换人/后续练级都不会重算，
        /// 防"1 级小号开门、满级大队进场"。</summary>
        public static int PackRandomValue(int tier, int snapshotTierIndex)
        {
            return Mathf.Clamp(tier, 1, 5) + Mathf.Clamp(snapshotTierIndex, 0, 8) * 100;
        }

        /// <summary>
        /// 生成一处随机据点（公会委托直建新副本入口，与深空扫描同池同威胁公式）：
        /// 仅从有守卫能力的池条目抽取（委托完成判定依赖敌对威胁）；档位由调用方按委托段位映射。
        /// </summary>
        public static Site GenerateRandomSite(Map homeMap, int tier)
        {
            if (homeMap == null)
                return null;
            ScanSiteEntry entry = CompDeepSpaceScanner.PickRandomSiteEntry(true);
            if (entry == null || entry.sitePart == null)
                return null;
            if (entry.factionGuards)
            {
                return GenerateDungeonSite(homeMap, entry.sitePart, tier,
                    entry.threatFactor, entry.label);
            }
            float threat = BaseThreatPoints(homeMap) * entry.threatFactor;
            return GenerateStockpileSite(homeMap, entry.sitePart, tier,
                threat, entry.mechGuardFallback, entry.label);
        }

        /// <summary>
        /// 生成非派系据点（既有三类资源点）：档位与段位快照同样打包进 randomValue（分档奖励与缩放用）；
        /// 守卫走原版机械集群 SitePart（mechGuardFallback 且装了 Royalty 时），沿用旧版行为。
        /// </summary>
        public static Site GenerateStockpileSite(Map homeMap, SitePartDef partDef, int tier,
            float threatPoints, bool mechGuardFallback, string label)
        {
            if (homeMap == null || partDef == null)
                return null;
            if (!TryFindTile(homeMap, out PlanetTile tile))
                return null;
            List<SitePartDefWithParams> parts = new List<SitePartDefWithParams>
            {
                new SitePartDefWithParams(partDef, new SitePartParams
                {
                    randomValue = PackRandomValue(tier, ProgressionProfile.TierOf(homeMap).tierIndex),
                    threatPoints = 0f,
                }),
            };
            if (mechGuardFallback && MechClusterPart != null)
            {
                parts.Add(new SitePartDefWithParams(MechClusterPart,
                    MechClusterPart.Worker.GenerateDefaultParams(threatPoints, tile, null)));
            }
            return FinalizeSite(parts, tile, null, label);
        }
    }

    /// <summary>
    /// 副本分档奖励生成（§3.1/§3.2）：副本 worker 与旧奖励堆 worker 共用。
    /// 静态 rewards 由调用方自行处理（旧 worker 既有逻辑）；此处只处理 tieredRewards/gearRewards。
    /// </summary>
    public static class DungeonRewardGen
    {
        /// <summary>从地图读据点档位（parms.randomValue % 100；旧存档/非法值按 I 档处理）。</summary>
        public static int TierOf(Map map, SitePartDef partDef)
        {
            Site site = map != null ? map.Parent as Site : null;
            if (site != null)
            {
                foreach (SitePart p in site.parts)
                {
                    if (p.def == partDef)
                        return TierOf(p);
                }
            }
            return 1;
        }

        /// <summary>直接按指定 SitePart 读档位（支持同 def 多实例各自读自己的 parms.randomValue）。</summary>
        public static int TierOf(SitePart part)
        {
            if (part != null && part.parms != null)
            {
                int t = part.parms.randomValue % 100;
                return t >= 1 && t <= 5 ? t : 1;
            }
            return 1;
        }

        /// <summary>从地图读段位快照（parms.randomValue / 100，§4.3）；旧存档无快照（=0 且 randomValue<100）
        /// 时回退取殖民地当前段位（近似旧行为）。</summary>
        public static int SnapshotTierIndex(Map map, SitePartDef partDef)
        {
            Site site = map != null ? map.Parent as Site : null;
            if (site != null)
            {
                foreach (SitePart p in site.parts)
                {
                    if (p.def == partDef)
                        return SnapshotTierIndex(p);
                }
            }
            return ProgressionProfile.TierOf(Find.AnyPlayerHomeMap).tierIndex;
        }

        /// <summary>直接按指定 SitePart 读段位快照（同 def 多实例各自读自己的 randomValue）。</summary>
        public static int SnapshotTierIndex(SitePart part)
        {
            if (part != null && part.parms != null && part.parms.randomValue >= 100)
                return Mathf.Clamp(part.parms.randomValue / 100, 0, 8);
            return ProgressionProfile.TierOf(Find.AnyPlayerHomeMap).tierIndex;
        }

        /// <summary>附魔模块掉落难度加成（快照段位 C 段 +1、S 段及以上 +2；无快照/低段为 0）。</summary>
        public static int SnapshotModuleBonus(int snapshotTierIndex)
        {
            if (snapshotTierIndex >= 6)
                return 2;
            if (snapshotTierIndex >= 3)
                return 1;
            return 0;
        }

        /// <summary>
        /// 生成分档奖励（tieredRewards）与装备箱（gearRewards）。
        /// cellPicker：以某格为中心找落点（返回 Invalid 时用 fallback 格）。
        /// 附魔模块掉落（§3.2 五档扩展）：数量 = 档位基础（scanTiers.moduleDrops）+ 快照段位难度加成，
        /// 模块档位池随扫描档位上移（LootRoll.RollModuleDrop）。
        /// 返回实际生成落地的物品总市价（不含被 itemFilter 过滤掉的物品），供迷宫巢穴包计入清层预算结算。
        /// </summary>
        public static float SpawnTiered(Map map, StockpileRewardExtension ext, int tier,
            System.Func<IntVec3, IntVec3> cellPicker, IntVec3 fallbackCenter, int snapshotTier = -1,
            System.Func<ThingDef, bool> itemFilter = null, System.Action<float> onFilteredValue = null)
        {
            float spawnedValue = 0f;
            if (ext == null)
                return spawnedValue;
            ScanTier tierCfg = CompDeepSpaceScanner.GetTierConfig(tier);
            if (ext.tieredRewards != null)
            {
                foreach (DungeonRewardEntry entry in ext.tieredRewards)
                {
                    if (entry == null || !entry.AvailableAt(tier))
                        continue;
                    int count = entry.countRange.RandomInRange;
                    if (count <= 0)
                        continue;
                    if (itemFilter != null && !itemFilter(entry.ThingDef))
                    {
                        onFilteredValue?.Invoke(entry.ThingDef.BaseMarketValue * count);
                        continue;
                    }
                    Thing stack = ThingMaker.MakeThing(entry.ThingDef);
                    stack.stackCount = count;
                    IntVec3 cell = cellPicker != null ? cellPicker(fallbackCenter) : fallbackCenter;
                    GenSpawn.Spawn(stack, cell.IsValid ? cell : fallbackCenter, map);
                    spawnedValue += stack.MarketValue * Mathf.Max(1, stack.stackCount);
                }
            }
            if (ext.gearRewards != null)
            {
                foreach (DungeonGearEntry gear in ext.gearRewards)
                {
                    if (gear == null || !gear.AvailableAt(tier))
                        continue;
                    int n = gear.count.RandomInRange;
                    for (int i = 0; i < n; i++)
                    {
                        ThingWithComps piece = DungeonGearGen.Generate(gear.kind, tierCfg.lootTier,
                            tierCfg.gearQualityMin, tierCfg.gearQualityMax);
                        if (piece == null)
                            continue;
                        if (itemFilter != null && !itemFilter(piece.def))
                        {
                            onFilteredValue?.Invoke(piece.MarketValue);
                            continue;
                        }
                        IntVec3 cell = cellPicker != null ? cellPicker(fallbackCenter) : fallbackCenter;
                        GenSpawn.Spawn(piece, cell.IsValid ? cell : fallbackCenter, map);
                        spawnedValue += piece.MarketValue * Mathf.Max(1, piece.stackCount);
                    }
                }
            }
            int modules = tierCfg.moduleDrops.RandomInRange + SnapshotModuleBonus(snapshotTier);
            for (int i = 0; i < modules; i++)
            {
                ThingDef modDef = LootRoll.RollModuleDrop(tier);
                if (modDef == null)
                    continue;
                Thing mod = ThingMaker.MakeThing(modDef);
                CompEnchantModule modComp = mod.TryGetComp<CompEnchantModule>();
                if (modComp != null)
                    modComp.rarityIndex = EnchantConfig.RollCraftRarity();
                IntVec3 cell = cellPicker != null ? cellPicker(fallbackCenter) : fallbackCenter;
                GenSpawn.Spawn(mod, cell.IsValid ? cell : fallbackCenter, map);
                spawnedValue += mod.MarketValue * Mathf.Max(1, mod.stackCount);
            }
            return spawnedValue;
        }
    }

    /// <summary>
    /// 副本据点 worker（mmt-dungeon-design.md §4）：PostMapGenerate 程序化布局——
    /// 外墙围合（1~2 入口）+ 奖励库房 + 守卫哨位（掩体/炮塔）+ 照明；Boss 巢穴为同 worker 加大参数 + 中央巢位。
    /// 守卫经宿主派系 PawnGroupMaker 产出（mod 单位自动在列）；炮塔全库扫描 + 同包加权 + 预算过滤（§4.4）；
    /// 供电走原版 GenStep_Power（与原版任务据点同机制）。无 Comp、无 per-tick 扫描。
    /// </summary>
    public class SitePartWorker_MMT_Dungeon : SitePartWorker
    {
        // ==================== 炮塔全库扫描缓存（Def 库运行期不变，只扫一次，§4.4） ====================

        /// <summary>1 威胁点折算 10 银币炮塔市价（与原 MarketValue/10 代理量级一致，但全池统一用真实 BaseMarketValue 记账）。</summary>
        public const float FortMarketValuePerThreatPoint = 10f;

        private static Map lastClaimMap;
        private static readonly HashSet<SitePart> claimedParts = new HashSet<SitePart>();

        private class TurretCandidate
        {
            public ThingDef def;
            public ModContentPack pack;
            public float costMarketValue;
            public bool needsPower;
        }

        private static List<TurretCandidate> turretCache;

        /// <summary>含子类的 Comp 存在判定（原版非泛型 HasComp(Type) 只比精确类型，会漏掉 CompInteractable 等子类）。</summary>
        private static bool HasCompAssignable(ThingDef def, Type compType)
        {
            if (def?.comps == null || compType == null)
                return false;
            for (int i = 0; i < def.comps.Count; i++)
            {
                CompProperties mc = def.comps[i];
                if (mc?.compClass != null && compType.IsAssignableFrom(mc.compClass))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 可自动开火炮塔判定：排除泡沫炮塔（不计常规敌对火力）、需弹药迫击炮、以及任何子类的
        /// CompMannable/CompInitiatable/CompCanBeDormant/CompInteractable（含火箭巢 CompInteractableRocketswarmLauncher）。
        /// </summary>
        private static bool IsAutoTurretCandidate(ThingDef d)
        {
            if (d?.building == null || d.building.turretGunDef == null)
                return false;
            if (d.thingClass != null && typeof(Building_TurretFoam).IsAssignableFrom(d.thingClass))
                return false;
            if (d.defName == "Turret_FoamTurret")
                return false;
            if (TurretGunUtility.NeedsShells(d))
                return false;
            if (HasCompAssignable(d, typeof(CompMannable))
                || HasCompAssignable(d, typeof(CompInitiatable))
                || HasCompAssignable(d, typeof(CompCanBeDormant))
                || HasCompAssignable(d, typeof(CompInteractable)))
                return false;
            return true;
        }

        /// <summary>炮塔是否可作宿主自动炮塔挂派系（蓝图盖章用）：排除操炮类建筑，避免迫击炮等被挂成宿主敌对炮塔。</summary>
        private static bool CanFactionOwnAutoTurret(ThingDef d)
        {
            return d?.building?.turretGunDef != null && !HasCompAssignable(d, typeof(CompMannable));
        }

        private static TechLevel EffectiveTurretTechLevel(ThingDef d)
        {
            if (d == null)
                return TechLevel.Undefined;
            return d.techLevel != TechLevel.Undefined
                ? d.techLevel
                : d.building?.turretGunDef?.techLevel ?? TechLevel.Undefined;
        }

        private static bool TurretTechAllowed(ThingDef d, TechLevel factionTech)
        {
            TechLevel eff = EffectiveTurretTechLevel(d);
            return factionTech == TechLevel.Undefined || eff == TechLevel.Undefined || (int)eff <= (int)factionTech;
        }

        private static float TurretMarketCost(ThingDef d)
        {
            float mv = d != null ? d.BaseMarketValue : 0f;
            if (float.IsNaN(mv) || float.IsInfinity(mv))
                mv = 0f;
            return Mathf.Max(10f, mv);
        }

        private static List<TurretCandidate> TurretCache
        {
            get
            {
                if (turretCache != null)
                    return turretCache;
                turretCache = new List<TurretCandidate>();
                foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (!IsAutoTurretCandidate(d))
                        continue;
                    if (MMTSettings.DungeonTurretBlacklisted(d.defName))
                        continue;
                    turretCache.Add(new TurretCandidate
                    {
                        def = d,
                        pack = d.modContentPack,
                        costMarketValue = TurretMarketCost(d),
                        needsPower = d.HasComp(typeof(CompPowerTrader)),
                    });
                }
                return turretCache;
            }
        }

        /// <summary>
        /// 炮塔选取（§4.4 优先级：扫描+预算过滤 → XML 白名单 → null 纯人力哨位）：
        /// 有效 techLevel（def 为 Undefined 时取 turretGunDef）≤ 宿主派系 techLevel、单座 BaseMarketValue 造价 ≤ 剩余工事市价预算；
        /// 同 modContentPack 权重 ×3。候选池与 XML 白名单统一执行科技/造价/安全过滤。
        /// </summary>
        private static TurretCandidate TryPickTurret(DungeonLayoutExtension layout, Faction faction, float budgetLeftMV)
        {
            if (float.IsNaN(budgetLeftMV) || float.IsInfinity(budgetLeftMV) || budgetLeftMV <= 0f)
                return null;
            TechLevel factionTech = faction?.def != null ? faction.def.techLevel : TechLevel.Undefined;
            ModContentPack factionPack = faction?.def?.modContentPack;
            List<Pair<TurretCandidate, float>> valid = new List<Pair<TurretCandidate, float>>();
            List<TurretCandidate> cache = TurretCache;
            for (int i = 0; i < cache.Count; i++)
            {
                TurretCandidate c = cache[i];
                if (c.costMarketValue > budgetLeftMV || !TurretTechAllowed(c.def, factionTech))
                    continue;
                float w = (c.pack != null && factionPack != null && factionPack == c.pack) ? 3f : 1f;
                valid.Add(new Pair<TurretCandidate, float>(c, w));
            }
            if (valid.Count > 0)
                return valid.RandomElementByWeight(p => p.Second).First;

            // XML 白名单兜底（候选池为空或都超预算/超科技时）
            if (layout != null && !layout.turretDefs.NullOrEmpty())
            {
                List<Pair<TurretCandidate, float>> whitelistValid = new List<Pair<TurretCandidate, float>>();
                for (int i = 0; i < layout.turretDefs.Count; i++)
                {
                    if (MMTSettings.DungeonTurretBlacklisted(layout.turretDefs[i]))
                        continue;
                    ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(layout.turretDefs[i]);
                    if (!IsAutoTurretCandidate(d) || !TurretTechAllowed(d, factionTech))
                        continue;
                    float cost = TurretMarketCost(d);
                    if (cost > budgetLeftMV)
                        continue;
                    whitelistValid.Add(new Pair<TurretCandidate, float>(new TurretCandidate
                    {
                        def = d,
                        pack = d.modContentPack,
                        costMarketValue = cost,
                        needsPower = d.HasComp(typeof(CompPowerTrader)),
                    }, d.modContentPack != null && d.modContentPack == factionPack ? 3f : 1f));
                }
                if (whitelistValid.Count > 0)
                    return whitelistValid.RandomElementByWeight(p => p.Second).First;
            }
            return null;
        }

        // ==================== 主流程 ====================

        public override void PostMapGenerate(Map map)
        {
            base.PostMapGenerate(map);
            Site site = map != null ? map.Parent as Site : null;
            if (site == null)
                return;
            // 跨地图防重刷兜底：即便外部逻辑强制重建同一 Site 的地图，也不重发守卫/Boss/奖励
            if (!GameComponent_DungeonSpawnState.TryMarkGenerated(site))
                return;

            EnemyGearBudgetUtil.PushSuppress();
            try
            {
                SitePart part = ClaimPart(map, site);
                int tier = DungeonRewardGen.TierOf(part);
                int snapshotTier = DungeonRewardGen.SnapshotTierIndex(part);
                // 同 Site 多副本 part 平分站点预算：每个 part 只拿自己威胁点 / 副本 part 数，不再各拿一份全额 T
                float rawT = DungeonSiteGen.SanitizeBudget(part != null && part.parms != null ? part.parms.threatPoints : 0f);
                int multiCount = Mathf.Max(1, site.parts.Count(p => p.def != null
                    && p.def.GetModExtension<DungeonLayoutExtension>() != null));
                float threatPoints = Mathf.Min(rawT, DungeonSiteGen.MaxSiteThreatPoints) / multiCount;
                DungeonLayoutExtension layout = def.GetModExtension<DungeonLayoutExtension>() ?? new DungeonLayoutExtension();
                StockpileRewardExtension rewardExt = def.GetModExtension<StockpileRewardExtension>();
                Faction faction = site.Faction;

                // 1. 先抽蓝图（只依赖 def/tier/map.Size），再按是否蓝图拆分预算 T（守卫 + 工事 + Boss ≤ T，上限 20000）；
                // 蓝图/AUR 增强蓝图自带工事不走 BuildPosts，工事份额并入守卫。
                DungeonBlueprint blueprint = DungeonBlueprintStore.PickFor(def, tier, map.Size);
                DungeonSiteGen.ComputeBudgetSplit(layout, threatPoints, snapshotTier, blueprint != null,
                    out float guardBudget, out float fortBudget, out float bossBudget);

                // 2. 守卫生成（先抽人不落位，§4.4 材质采样要用其装备）：主守卫预算扣除锚点预留份额，
                // 蓝图守卫锚点条目在盖章时全量入列（不做位置剔除），故盖章前即可精确预估锚点数量
                float anchorReserve = Mathf.Min(guardBudget * 0.35f,
                    CountBlueprintGuardAnchors(blueprint) * GuardAnchorMaxPoints);
                float mainGuardBudget = Mathf.Max(0f, guardBudget - anchorReserve);
                List<Pawn> guards = null;
                if (faction != null && mainGuardBudget > 0f)
                    guards = GenerateGuards(faction, mainGuardBudget, map);

                // 墙体/掩体材质：守卫装备采样优先（§4.4），回退 XML/默认
                ThingDef wallDef = layout.ResolveWallDef();
                ThingDef wallStuff = SampleStuffFromGuards(guards) ?? layout.ResolveWallStuff(wallDef);

                // 3. 布局中心：地图中心附近找可建造区（蓝图为其外接矩形半径）
                int half = blueprint != null
                    ? Mathf.Max(blueprint.width, blueprint.height) / 2 + 1
                    : layout.wallRadiusRange.RandomInRange;
                IntVec3 center = FindLayoutCenter(map, half);

                List<IntVec3> postCells;
                bool poweredTurret;
                List<IntVec3> indoorCells = null;
                // 蓝图锚点（Boss/守卫）：盖章时记录落点，生成阶段按锚点生成指定生物
                List<DungeonAnchorPoint> bossAnchors = new List<DungeonAnchorPoint>();
                List<DungeonAnchorPoint> guardAnchors = new List<DungeonAnchorPoint>();
                if (blueprint != null && blueprint.UsesExtendedStamp)
                {
                    // 城市废墟/导出扩展蓝图：清场铺地形 + 剥离跨层结构与 AUR 原生箱，只取地图，守卫/Boss/奖励仍走下方 MMT 原链路
                    poweredTurret = StampUrbanRuinsBlueprint(map, blueprint, layout, faction, rewardExt, tier,
                        out postCells, out center, out half, out indoorCells, bossAnchors, guardAnchors);
                }
                else if (blueprint != null)
                {
                    // 蓝图路径：逐条落建筑（炮塔挂宿主派系），奖励散布内部空格（无独立库房）
                    poweredTurret = StampBlueprint(map, blueprint, center, faction, out postCells,
                        bossAnchors, guardAnchors);
                    SpawnRewards(map, CellRect.CenteredOn(center, half - 1), rewardExt, tier, snapshotTier);
                }
                else
                {
                    // 4. 外墙 + 入口
                    List<IntVec3> entranceCells;
                    List<IntVec3> innerGateCells;
                    BuildWalls(map, center, half, wallDef, wallStuff, layout, out entranceCells, out innerGateCells);

                    // 5. 奖励库房（Boss 巢穴：库房偏移，中央留开阔巢位）
                    IntVec3 vaultCenter = center;
                    if (layout.HasBossNest)
                        vaultCenter = center + new IntVec3(layout.vaultRadiusRange.max + 3, 0, 0);
                    int vaultHalf = layout.vaultRadiusRange.RandomInRange;
                    CellRect vaultInterior = BuildVault(map, vaultCenter, vaultHalf, wallDef, wallStuff, layout, faction);

                    // 6. 奖励堆 + 装备箱
                    SpawnRewards(map, vaultInterior, rewardExt, tier, snapshotTier);

                    // 7. 守卫哨位（掩体 + 预算内炮塔）与照明
                    poweredTurret = BuildPosts(map, center, half, layout, faction, wallStuff,
                        entranceCells, innerGateCells, fortBudget, out postCells);
                    BuildLights(map, center, half, layout, faction);
                }

                // 8. 守卫落位 + lord（敌意全走原版机制）；类人守卫按快照段位掷精英词缀（§5.2）
                Lord lord = null;
                if (guards != null && guards.Count > 0)
                {
                    lord = LordMaker.MakeNewLord(faction,
                        new LordJob_SitePawns(faction, center, Rand.RangeInclusive(2500, 5000)), map);
                    SpawnGuards(map, guards, postCells, center, half, lord, snapshotTier, indoorCells);
                }
                // 本据点已入场派系表：守卫锚点/额外派系/Boss 若要引入不同派系，必须对玩家敌对且与本表全部派系互不敌对
                List<Faction> usedFactions = new List<Faction>();
                if (faction != null)
                    usedFactions.Add(faction);

                // 守卫锚点增援：花锚点预留预算（200~400 申请额与实际小队 CP 双重扣减，anchorBudgetLeft 耗尽即停）
                if (guardAnchors.Count > 0 && anchorReserve > 0f)
                    SpawnAnchorGuards(map, guardAnchors, faction, ref lord, center, snapshotTier, usedFactions, anchorReserve);

                // 9. Boss 共享同一 bossBudget：先花 Boss 锚点（显式指定优先），再花剩余给随机 Boss 池（不再额外白叠）
                float bossBudgetLeft = bossBudget;
                HashSet<PawnKindDef> spawnedBossKinds = new HashSet<PawnKindDef>();
                if (bossAnchors.Count > 0 && bossBudgetLeft > 0f)
                    SpawnAnchorBosses(map, bossAnchors, faction, lord, center, snapshotTier, indoorCells,
                        usedFactions, ref bossBudgetLeft, spawnedBossKinds);
                TrySpawnBoss(map, layout, faction, center, lord, bossBudgetLeft,
                    snapshotTier, indoorCells, usedFactions, spawnedBossKinds);

                // 10. 防空图保底：预算本应有怪但最终全图无任何敌对 pawn（PGM 与 options 全失败等），补少量机械守卫
                bool hasMechCluster = DungeonSiteGen.MechClusterPart != null
                    && site.parts.Any(p => p.def == DungeonSiteGen.MechClusterPart);
                if (!hasMechCluster && (guardBudget > 0f || bossBudget > 0f) && !HasAnyHostilePawn(map))
                    SpawnEmergencyGuards(map, faction, guardBudget, postCells, center, half, snapshotTier, indoorCells);

                // 11. 炮塔供电：原版 GenStep_Power（与任务据点同机制，自动接发电机+电池+电缆）
                if (poweredTurret)
                    new GenStep_Power().Generate(map, new GenStepParams());
            }
            finally
            {
                EnemyGearBudgetUtil.PopSuppress();
            }
        }

        /// <summary>同 def 多实例 SitePart 认领：worker 在 Site.PostMapGenerate 内逐 part 顺序调用，按地图重置已认领集合。</summary>
        private SitePart ClaimPart(Map map, Site site)
        {
            if (lastClaimMap != map)
            {
                lastClaimMap = map;
                claimedParts.Clear();
            }
            foreach (SitePart p in site.parts)
            {
                if (p.def == def && !claimedParts.Contains(p))
                {
                    claimedParts.Add(p);
                    return p;
                }
            }
            foreach (SitePart p in site.parts)
            {
                if (p.def == def)
                    return p;
            }
            return null;
        }

        private static int CountBlueprintGuardAnchors(DungeonBlueprint bp)
        {
            if (bp?.entries == null)
                return 0;
            int count = 0;
            for (int i = 0; i < bp.entries.Count; i++)
            {
                string defName = bp.entries[i]?.defName;
                if (defName.NullOrEmpty())
                    continue;
                ThingDef bd = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                CompProperties_DungeonAnchor props = bd?.GetCompProperties<CompProperties_DungeonAnchor>();
                if (props != null && props.kind == DungeonAnchorKind.Guard)
                    count++;
            }
            return count;
        }

        // ==================== 守卫 ====================

        /// <summary>
        /// 经宿主派系普通战斗 PawnGroupMaker 抽组守卫（预算严格在 [points, 1.15×points]，无 500 下限）：
        /// 先用 CanGenerateFrom 过滤出当前预算可生成组，按 commonality 权重抽取；产空或无可用 maker 时按 options
        /// 以 CP（PawnGenOption.Cost）严格记账兜底（第 1 只仅在最便宜项 ≤ budget×1.15 时允许兜底一次）。
        /// </summary>
        private static List<Pawn> GenerateGuards(Faction faction, float points, Map map)
        {
            List<Pawn> pawns = new List<Pawn>();
            if (faction?.def?.pawnGroupMakers == null || map == null
                || float.IsNaN(points) || float.IsInfinity(points) || points <= 0f)
                return pawns;

            List<PawnGroupMaker> normalMakers = new List<PawnGroupMaker>();
            List<float> budgets = new List<float>();
            List<Pair<PawnGroupMaker, float>> canGenerate = new List<Pair<PawnGroupMaker, float>>();
            foreach (PawnGroupMaker m in faction.def.pawnGroupMakers)
            {
                if (!DungeonSiteGen.IsNormalCombatMaker(m) || !DungeonSiteGen.HasValidFighterOption(faction, m))
                    continue;
                float makerBudget = DungeonSiteGen.ComputeMakerBudget(m, faction, points, map.Tile);
                PawnGroupMakerParms probe = DungeonSiteGen.MakeGuardGroupParms(faction, makerBudget, m.kindDef, map.Tile);
                normalMakers.Add(m);
                budgets.Add(makerBudget);
                if (DungeonSiteGen.CanMakerGenerate(m, probe))
                    canGenerate.Add(new Pair<PawnGroupMaker, float>(m, makerBudget));
            }

            PawnGroupMaker pgm = null;
            float budget = points;
            if (canGenerate.Count > 0)
            {
                Pair<PawnGroupMaker, float> chosen = canGenerate.RandomElementByWeight(p => Mathf.Max(0.01f, p.First.commonality));
                pgm = chosen.First;
                budget = chosen.Second;
            }
            else if (normalMakers.Count > 0)
            {
                pgm = normalMakers[0];
                budget = budgets[0];
            }

            if (pgm != null)
            {
                PawnGroupMakerParms parms = DungeonSiteGen.MakeGuardGroupParms(faction, budget, pgm.kindDef, map.Tile);
                try
                {
                    IEnumerable<Pawn> generated = pgm.GeneratePawns(parms, false);
                    if (generated != null)
                    {
                        foreach (Pawn p in generated)
                        {
                            if (p != null)
                                pawns.Add(p);
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Warning("[MMT] 副本守卫组生成异常（派系 " + faction.def.defName + "，改用 PawnKind 直接生成）：" + e.Message);
                }
            }

            // 兼容兜底：PawnGroupMaker 产不出人时，按 options 以 CP 严格预算直接掷 PawnKind（防无限循环与超支）
            if (pawns.Count == 0 && pgm != null)
            {
                List<PawnGenOption> opts = pgm.options.FindAll(o => o?.kind != null && o.kind.isFighter
                    && o.kind.combatPower > 0f && !float.IsInfinity(o.kind.combatPower)
                    && o.selectionWeight > 0f && BossPool.FactionSupportsKind(faction, o.kind));
                if (opts.Count > 0)
                {
                    float minCost = opts.Min(o => OptionCost(o));
                    int maxPerKind = Mathf.Min(12, Mathf.Max(2, Mathf.CeilToInt(budget / Mathf.Max(30f, minCost))));
                    Dictionary<PawnKindDef, int> kindCounts = new Dictionary<PawnKindDef, int>();
                    float spent = 0f;
                    int count = 0;
                    int guard = 0;
                    bool firstFallbackUsed = false;
                    while (guard++ < 64 && count < 32)
                    {
                        List<PawnGenOption> affordable = new List<PawnGenOption>();
                        for (int i = 0; i < opts.Count; i++)
                        {
                            PawnGenOption o = opts[i];
                            kindCounts.TryGetValue(o.kind, out int kc);
                            if (kc < maxPerKind && spent + OptionCost(o) <= budget)
                                affordable.Add(o);
                        }
                        bool cheapestFallback = false;
                        if (affordable.Count == 0)
                        {
                            // 仅第 1 只且最便宜 option 成本 ≤ budget×1.15 时允许拿一次 cheapest，之后剩余买不起任何 option 立即停
                            if (count != 0 || firstFallbackUsed || minCost > budget * 1.15f)
                                break;
                            PawnGenOption cheapest = opts[0];
                            for (int i = 1; i < opts.Count; i++)
                            {
                                if (OptionCost(opts[i]) < OptionCost(cheapest))
                                    cheapest = opts[i];
                            }
                            affordable.Add(cheapest);
                            cheapestFallback = true;
                            firstFallbackUsed = true;
                        }
                        PawnGenOption opt = affordable.RandomElementByWeight(o => Mathf.Max(0.01f, o.selectionWeight));
                        PawnKindDef kind = opt.kind;
                        float cost = OptionCost(opt);
                        if (!cheapestFallback && spent + cost > budget)
                            break;
                        try
                        {
                            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction,
                                PawnGenerationContext.NonPlayer, map.Tile, mustBeCapableOfViolence: true));
                            if (p == null)
                                break;
                            pawns.Add(p);
                            spent += cost;
                            count++;
                            kindCounts.TryGetValue(kind, out int kc);
                            kindCounts[kind] = kc + 1;
                        }
                        catch (Exception e)
                        {
                            Log.Warning("[MMT] 副本守卫 PawnKind 生成跳过（" + kind.defName + "）：" + e.Message);
                            break;
                        }
                    }
                }
            }
            return pawns;
        }

        private static float OptionCost(PawnGenOption o)
        {
            float c = o != null ? o.Cost : 0f;
            if (float.IsNaN(c) || float.IsInfinity(c) || c < 1f)
                c = o?.kind != null && !float.IsNaN(o.kind.combatPower) ? o.kind.combatPower : 1f;
            if (float.IsNaN(c) || float.IsInfinity(c) || c < 1f)
                return 1f;
            return c;
        }

        private static void ShuffleInPlace(List<IntVec3> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rand.Range(0, i + 1);
                IntVec3 tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        /// <summary>守卫落位：优先哨位旁，其次据点内部空位；全部加入 lord；
        /// 传入 indoorCells（城市废墟室内格池）时只落在有屋顶室内格，不散到街道/泥地；
        /// 类人个体按快照段位掷精英词缀（§5.2：A 段 10% 起步每段 +10%）。</summary>
        private static void SpawnGuards(Map map, List<Pawn> guards, List<IntVec3> postCells,
            IntVec3 center, int half, Lord lord, int snapshotTier, List<IntVec3> indoorCells = null)
        {
            bool indoorOnly = indoorCells != null && indoorCells.Count > 0;
            List<IntVec3> fallbackPool = indoorOnly ? new List<IntVec3>(indoorCells) : null;
            if (fallbackPool != null)
                ShuffleInPlace(fallbackPool);
            int fallbackIdx = 0;
            for (int i = 0; i < guards.Count; i++)
            {
                IntVec3 near = (postCells.Count > 0)
                    ? postCells[i % postCells.Count]
                    : center;
                IntVec3 cell;
                bool found;
                if (indoorOnly)
                    found = CellFinder.TryFindRandomSpawnCellForPawnNear(near, map, out cell, 4,
                        c => c.Roofed(map) && c.GetFirstBuilding(map) == null);
                else
                    found = CellFinder.TryFindRandomSpawnCellForPawnNear(near, map, out cell, 6);
                if (!found)
                {
                    if (indoorOnly)
                    {
                        cell = center;
                        while (fallbackIdx < fallbackPool.Count)
                        {
                            IntVec3 cand = fallbackPool[fallbackIdx++];
                            if (cand.Standable(map) && cand.GetFirstPawn(map) == null)
                            {
                                cell = cand;
                                break;
                            }
                        }
                    }
                    else if (!CellFinder.TryFindRandomSpawnCellForPawnNear(center, map, out cell, half))
                        cell = center;
                }
                GenSpawn.Spawn(guards[i], cell, map);
                lord?.AddPawn(guards[i]);
                EliteAffixUtil.ApplyEliteGuard(guards[i], snapshotTier);
            }
        }

        /// <summary>守卫锚点小队威胁预算申请区间（受锚点总预留预算约束，不随据点威胁额外放大）。</summary>
        public const float GuardAnchorMinPoints = 200f;
        public const float GuardAnchorMaxPoints = 400f;

        private static float BossEffectiveCost(PawnKindDef kind)
        {
            if (kind == null)
                return float.PositiveInfinity;
            float cost = BossPool.EffectiveBossCost(kind);
            if (float.IsNaN(cost) || float.IsInfinity(cost) || cost < 0f)
                return float.PositiveInfinity;
            return cost;
        }

        /// <summary>
        /// 随机 Boss 池生成（§4.7 池化选取，可多只）：预算来自 ComputeBudgetSplit 扣除 Boss 锚点已花份额后的
        /// bossBudgetLeft（总 Boss 预算与守卫/工事合并不超过站点 T），并在消耗时扣减（按 EffectiveBossCost 记账）。
        /// BossPool 按战力贴合预算从「白名单 ∪ 自动扫描」抽选，抽选战力下限按快照段位档位化（MinCombatPowerForTier）；
        /// Boss 派系经 ResolveDungeonBossFaction 保证对玩家敌对且与已入场派系互不敌对；生成后按快照段位挂 Boss 缩放与精英词缀。
        /// 槽位失败补位按「剩余预算 = bossBudgetLeftTotal - spentBossCost」重抽，excludeKinds 累计排除本槽已试与已成功种类，
        /// 补位前再校验 EffectiveBossCost ≤ remainingBudget；仅初次 PickBosses 的首只 1.5 倍兜底例外。
        /// </summary>
        private static void TrySpawnBoss(Map map, DungeonLayoutExtension layout, Faction faction,
            IntVec3 center, Lord lord, float remainingBossBudget, int snapshotTier,
            List<IntVec3> indoorCells = null, List<Faction> usedFactions = null,
            HashSet<PawnKindDef> spawnedKinds = null)
        {
            if (layout == null || !layout.HasBossNest)
                return;
            MMT_ProgressionTierDef tierDef = ProgressionProfile.TierByIndex(snapshotTier);
            float budgetFactor = tierDef != null ? tierDef.bossBudgetFactor : 0f;
            if (budgetFactor <= 0f || float.IsNaN(budgetFactor))
                return;
            if (float.IsNaN(remainingBossBudget) || float.IsInfinity(remainingBossBudget) || remainingBossBudget <= 0f)
                return;
            if (spawnedKinds == null)
                spawnedKinds = new HashSet<PawnKindDef>();
            float minCombatPower = BossPool.MinCombatPowerForTier(snapshotTier);
            List<PawnKindDef> kinds = BossPool.PickBosses(remainingBossBudget,
                layout.bossCountRange, layout.bossPawnKindDefNames, minCombatPower, excludeKinds: spawnedKinds);
            if (kinds == null || kinds.Count == 0)
                return;
            Dictionary<Faction, Lord> nestLords = new Dictionary<Faction, Lord>();
            float bossBudgetLeftTotal = remainingBossBudget;
            float spentBossCost = 0f;
            for (int i = 0; i < kinds.Count; i++)
            {
                PawnKindDef firstKind = kinds[i];
                if (firstKind == null)
                    continue;
                float remaining = Mathf.Max(0f, bossBudgetLeftTotal - spentBossCost);
                float cost = BossEffectiveCost(firstKind);
                bool allowFirstFallback = (i == 0 && spentBossCost <= 0f);
                Pawn boss = null;
                if (cost <= remaining || allowFirstFallback)
                {
                    boss = SpawnOneBoss(map, firstKind, faction, lord, nestLords, center, center,
                        snapshotTier, indoorCells, usedFactions);
                    if (boss != null)
                    {
                        spentBossCost += cost;
                        spawnedKinds.Add(firstKind);
                    }
                }
                // 例如类人 Boss 抽到虫巢/机械族宿主且无互不敌对的类人派系时，重抽能落进预算且派系兼容的 Boss 补位
                HashSet<PawnKindDef> tried = new HashSet<PawnKindDef>(spawnedKinds) { firstKind };
                for (int retry = 0; boss == null && retry < 3; retry++)
                {
                    remaining = Mathf.Max(0f, bossBudgetLeftTotal - spentBossCost);
                    if (remaining <= 0f)
                        break;
                    List<PawnKindDef> alt = BossPool.PickBosses(remaining, new IntRange(1, 1),
                        layout.bossPawnKindDefNames, minCombatPower, excludeKinds: tried);
                    if (alt == null)
                        continue;
                    for (int j = 0; j < alt.Count; j++)
                    {
                        PawnKindDef altKind = alt[j];
                        if (altKind == null || !tried.Add(altKind))
                            continue;
                        float altCost = BossEffectiveCost(altKind);
                        if (altCost > remaining && spawnedKinds.Count > 0)
                            continue; // 已有 Boss 在场时严格不超剩余预算；巢穴尚无任何 Boss 时允许首只保底落图（失败的 altKind 已入 tried）
                        boss = SpawnOneBoss(map, altKind, faction, lord, nestLords, center, center,
                            snapshotTier, indoorCells, usedFactions);
                        if (boss != null)
                        {
                            spentBossCost += altCost;
                            spawnedKinds.Add(altKind);
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>生成单只 Boss 并挂 lord/缩放（随机 Boss 池与 Boss 锚点共用）：派系经 ResolveDungeonBossFaction
        /// 解析（尽量宿主派系；不同派系保证与宿主/已入场派系互不敌对且对玩家敌对），生成落位、lord 归属
        /// （宿主派系→守卫 lord；独立派系→守巢 lord 按派系共享）、Boss 分级缩放。失败/无兼容派系返回 null。</summary>
        private static Pawn SpawnOneBoss(Map map, PawnKindDef kind, Faction siteFaction, Lord guardLord,
            Dictionary<Faction, Lord> nestLords, IntVec3 nestCenter, IntVec3 spawnNear, int snapshotTier,
            List<IntVec3> indoorCells = null, List<Faction> usedFactions = null)
        {
            Faction bossFaction = ResolveDungeonBossFaction(kind, siteFaction, usedFactions);
            if (bossFaction == null)
                return null; // 类人绝不挂非 humanlikeFaction 或敌对派系；无兼容派系宁可跳过也不引红字/内讧
            Pawn boss = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, bossFaction,
                PawnGenerationContext.NonPlayer, map.Tile, mustBeCapableOfViolence: true));
            if (boss == null)
                return null;
            bool indoorOnly = indoorCells != null && indoorCells.Count > 0;
            IntVec3 cell;
            bool foundCell;
            if (indoorOnly)
                foundCell = CellFinder.TryFindRandomSpawnCellForPawnNear(spawnNear, map, out cell, 8,
                    c => c.Roofed(map) && c.GetFirstBuilding(map) == null);
            else
                foundCell = CellFinder.TryFindRandomSpawnCellForPawnNear(spawnNear, map, out cell, 5);
            if (!foundCell)
                cell = indoorOnly ? indoorCells[Rand.Range(0, indoorCells.Count)] : spawnNear;
            GenSpawn.Spawn(boss, cell, map);
            if (bossFaction == siteFaction && guardLord != null)
                guardLord.AddPawn(boss);
            else
            {
                // 独立但互不敌对的派系 Boss：守巢 lord——驻守巢位、敌人进入索敌范围才进击；
                // 同派系多只 Boss 共享一个 lord
                Lord nestLord;
                if (!nestLords.TryGetValue(bossFaction, out nestLord))
                {
                    nestLord = LordMaker.MakeNewLord(bossFaction,
                        new LordJob_SitePawns(bossFaction, nestCenter, Rand.RangeInclusive(2500, 5000)), map);
                    nestLords[bossFaction] = nestLord;
                }
                nestLord.AddPawn(boss);
            }
            if (usedFactions != null && !usedFactions.Contains(bossFaction))
                usedFactions.Add(bossFaction);
            // Boss 分级缩放 Hediff + 精英词缀（§5.1/§5.2，按快照段位结算）
            EliteAffixUtil.ApplyBossRank(boss, snapshotTier);
            return boss;
        }

        /// <summary>副本 Boss 派系选取：优先宿主派系（同派系最稳）；不行再按 BossPool 自然派系→魔物中立派系→
        /// 其它兼容派系顺序找候选。所有候选必须对玩家敌对、无派系/背景红字风险，且与宿主及 usedFactions 全部互不敌对。</summary>
        private static Faction ResolveDungeonBossFaction(PawnKindDef kind, Faction siteFaction, List<Faction> usedFactions)
        {
            if (kind?.RaceProps == null || Find.FactionManager == null)
                return null;
            List<Faction> candidates = new List<Faction>();
            if (siteFaction != null)
                candidates.Add(siteFaction);

            Faction natural = BossPool.ResolveBossFaction(kind, siteFaction);
            if (natural != null && !candidates.Contains(natural))
                candidates.Add(natural);
            if (natural?.def != null)
            {
                foreach (Faction f in Find.FactionManager.AllFactions)
                {
                    if (f != null && f.def == natural.def && !candidates.Contains(f))
                        candidates.Add(f);
                }
            }

            // 非人类 Boss 在宿主/原生派系与守卫敌对时，优先落进魔物派系（已对玩家敌对、对其它 NPC 中立）
            if (!kind.RaceProps.Humanlike)
            {
                Faction monster = MMTMonsterFaction.Get;
                if (monster != null && !candidates.Contains(monster))
                    candidates.Add(monster);
            }

            foreach (Faction f in Find.FactionManager.AllFactions)
            {
                if (f != null && !candidates.Contains(f))
                    candidates.Add(f);
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                Faction f = candidates[i];
                if (!BossPool.FactionSupportsKind(f, kind) || !BossPool.IsHostileToPlayerSafe(f))
                    continue;
                if (MMTSettings.DungeonFactionBlacklisted(f.def.defName))
                    continue;
                if (siteFaction != null && f != siteFaction
                    && BossPool.AreHostileToEachOther(f, siteFaction))
                    continue;
                if (usedFactions != null)
                {
                    bool conflict = false;
                    for (int j = 0; j < usedFactions.Count; j++)
                    {
                        Faction u = usedFactions[j];
                        if (u != null && f != u && BossPool.AreHostileToEachOther(f, u))
                        {
                            conflict = true;
                            break;
                        }
                    }
                    if (conflict)
                        continue;
                }
                return f;
            }
            return null;
        }

        /// <summary>Boss 锚点生成：按锚点指定的 PawnKindDef 在锚点位生成 Boss（未指定/解析失败/无兼容派系静默跳过）。
        /// 从共享 bossBudgetLeft 先扣费（EffectiveBossCost ≤ bossBudgetLeft 才生成），落位传 indoorCells（AUR 室内池只落室内）。</summary>
        private static void SpawnAnchorBosses(Map map, List<DungeonAnchorPoint> anchors, Faction siteFaction,
            Lord guardLord, IntVec3 center, int snapshotTier, List<IntVec3> indoorCells,
            List<Faction> usedFactions, ref float bossBudgetLeft, HashSet<PawnKindDef> spawnedKinds)
        {
            if (bossBudgetLeft <= 0f || float.IsNaN(bossBudgetLeft) || float.IsInfinity(bossBudgetLeft))
                return;
            Dictionary<Faction, Lord> nestLords = new Dictionary<Faction, Lord>();
            for (int i = 0; i < anchors.Count && bossBudgetLeft > 0f; i++)
            {
                if (anchors[i].Config.NullOrEmpty())
                    continue;
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(anchors[i].Config);
                if (kind == null)
                    continue;
                float cost = BossEffectiveCost(kind);
                if (cost > bossBudgetLeft)
                    continue;
                Pawn boss = SpawnOneBoss(map, kind, siteFaction, guardLord, nestLords, center, anchors[i].Cell, snapshotTier,
                    indoorCells, usedFactions);
                if (boss != null)
                {
                    bossBudgetLeft = Mathf.Max(0f, bossBudgetLeft - cost);
                    if (spawnedKinds != null)
                        spawnedKinds.Add(kind);
                }
            }
        }

        /// <summary>守卫锚点生成：按锚点指定派系（未指定、世界上无可用实例、或与宿主/已入场派系敌对时回退宿主派系）
        /// 生成一小队守卫（单队申请 200~400，受 anchorBudgetTotal 总预留约束并按实际小队 CP 扣减，余额 ≤20 停），落在锚点旁；
        /// 宿主派系守卫并入据点守卫 lord（无守卫时补建），其它互不敌对的派系各挂守巢 lord。全部按快照段位掷精英词缀。</summary>
        private static void SpawnAnchorGuards(Map map, List<DungeonAnchorPoint> anchors, Faction siteFaction,
            ref Lord lord, IntVec3 center, int snapshotTier, List<Faction> usedFactions, float anchorBudgetTotal)
        {
            float anchorBudgetLeft = DungeonSiteGen.SanitizeBudget(anchorBudgetTotal);
            Dictionary<Faction, Lord> nestLords = null;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (anchorBudgetLeft <= 20f)
                    break;
                Faction anchorFaction = ResolveAnchorFaction(anchors[i].Config, siteFaction, usedFactions)
                    ?? siteFaction;
                if (anchorFaction == null)
                    continue;
                // 双保险：回退后仍确认与宿主/已入场派系不互殴
                if (!IsFactionCompatibleWithSite(anchorFaction, siteFaction, usedFactions))
                    continue;
                float roll = Rand.Range(GuardAnchorMinPoints, GuardAnchorMaxPoints);
                List<Pawn> squad = GenerateGuards(anchorFaction, Mathf.Min(roll, anchorBudgetLeft), map);
                if (squad == null || squad.Count == 0)
                    continue;
                float squadCost = 0f;
                for (int s = 0; s < squad.Count; s++)
                {
                    if (squad[s]?.kindDef != null)
                        squadCost += Mathf.Max(0f, squad[s].kindDef.combatPower);
                }
                anchorBudgetLeft = Mathf.Max(0f, anchorBudgetLeft - squadCost);
                if (usedFactions != null && !usedFactions.Contains(anchorFaction))
                    usedFactions.Add(anchorFaction);
                for (int j = 0; j < squad.Count; j++)
                {
                    IntVec3 cell;
                    if (!CellFinder.TryFindRandomSpawnCellForPawnNear(anchors[i].Cell, map, out cell, 4))
                        cell = anchors[i].Cell;
                    GenSpawn.Spawn(squad[j], cell, map);
                    if (anchorFaction == siteFaction)
                    {
                        if (lord == null)
                        {
                            lord = LordMaker.MakeNewLord(siteFaction,
                                new LordJob_SitePawns(siteFaction, center,
                                    Rand.RangeInclusive(2500, 5000)), map);
                        }
                        lord.AddPawn(squad[j]);
                    }
                    else
                    {
                        if (nestLords == null)
                            nestLords = new Dictionary<Faction, Lord>();
                        Lord nestLord;
                        if (!nestLords.TryGetValue(anchorFaction, out nestLord))
                        {
                            nestLord = LordMaker.MakeNewLord(anchorFaction,
                                new LordJob_SitePawns(anchorFaction, center,
                                    Rand.RangeInclusive(2500, 5000)), map);
                            nestLords[anchorFaction] = nestLord;
                        }
                        nestLord.AddPawn(squad[j]);
                    }
                    EliteAffixUtil.ApplyEliteGuard(squad[j], snapshotTier);
                }
            }
        }

        private static bool HasAnyHostilePawn(Map map)
        {
            if (map == null || map.mapPawns == null || map.mapPawns.AllPawnsSpawned == null)
                return false;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null && !p.Dead && BossPool.IsHostileToPlayerSafe(p.Faction))
                    return true;
            }
            return false;
        }

        /// <summary>防空图保底：PGM 与 options 全失败且非 MechCluster 图时，用原版机械族 Scyther 按守卫预算补 1~8 只，避免纯送奖励空图。</summary>
        private static void SpawnEmergencyGuards(Map map, Faction fallbackFaction, float guardBudget,
            List<IntVec3> postCells, IntVec3 center, int half, int snapshotTier, List<IntVec3> indoorCells)
        {
            Faction mechFaction = Faction.OfMechanoids ?? fallbackFaction;
            PawnKindDef scyther = PawnKindDefOf.Mech_Scyther
                ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("Mech_Scyther");
            if (mechFaction == null || scyther == null || map == null)
                return;
            float unitCp = scyther.combatPower > 0f ? scyther.combatPower : 150f;
            float budget = DungeonSiteGen.SanitizeBudget(guardBudget);
            int count = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(budget, unitCp) / Mathf.Max(1f, unitCp)), 1, 8);
            List<Pawn> pawns = new List<Pawn>();
            for (int i = 0; i < count; i++)
            {
                try
                {
                    Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(scyther, mechFaction,
                        PawnGenerationContext.NonPlayer, map.Tile, mustBeCapableOfViolence: true));
                    if (p != null)
                        pawns.Add(p);
                }
                catch (Exception e)
                {
                    Log.Warning("[MMT] 副本防空图保底机械守卫生成异常：" + e.Message);
                    break;
                }
            }
            if (pawns.Count == 0)
                return;
            Lord lord = LordMaker.MakeNewLord(mechFaction,
                new LordJob_SitePawns(mechFaction, center, Rand.RangeInclusive(2500, 5000)), map);
            SpawnGuards(map, pawns, postCells, center, half, lord, snapshotTier, indoorCells);
        }

        private static bool IsFactionCompatibleWithSite(Faction f, Faction siteFaction, List<Faction> usedFactions)
        {
            if (f == null)
                return false;
            if (siteFaction != null && f != siteFaction && BossPool.AreHostileToEachOther(f, siteFaction))
                return false;
            if (usedFactions != null)
            {
                for (int i = 0; i < usedFactions.Count; i++)
                {
                    Faction u = usedFactions[i];
                    if (u != null && f != u && BossPool.AreHostileToEachOther(f, u))
                        return false;
                }
            }
            return true;
        }

        /// <summary>按 FactionDef defName 解析锚点守卫派系：未指定/世界上无可用实例返回 null（回退宿主派系）。
        /// 显式指定派系仅在「对玩家敌对且与宿主/已入场派系互不敌对」时采用（优先选与宿主同派系的实例），否则返回 null 回退宿主派系。</summary>
        private static Faction ResolveAnchorFaction(string factionDefName, Faction siteFaction = null,
            List<Faction> usedFactions = null)
        {
            if (factionDefName.NullOrEmpty())
                return null;
            FactionDef fd = DefDatabase<FactionDef>.GetNamedSilentFail(factionDefName);
            if (fd == null || Find.FactionManager == null)
                return null;
            foreach (Faction f in Find.FactionManager.AllFactions)
            {
                if (f == null || f.def != fd || f.defeated || f.temporary)
                    continue;
                if (!BossPool.IsHostileToPlayerSafe(f) || MMTSettings.DungeonFactionBlacklisted(f.def.defName))
                    continue;
                if (IsFactionCompatibleWithSite(f, siteFaction, usedFactions))
                    return f;
            }
            // 显式指定的派系全部与宿主/已入场守卫敌对时，宁可用宿主同派系也不放进混战区
            return null;
        }

        // ==================== 材质采样（§4.4） ====================

        /// <summary>统计守卫武器/服装的 StuffDef 出现频次，得票最高者作为墙体与掩体材质（采不到返回 null）。</summary>
        private static ThingDef SampleStuffFromGuards(List<Pawn> guards)
        {
            if (guards == null || guards.Count == 0)
                return null;
            Dictionary<ThingDef, int> votes = new Dictionary<ThingDef, int>();
            for (int i = 0; i < guards.Count; i++)
            {
                CountStuff(votes, guards[i].equipment?.Primary);
                List<Apparel> worn = guards[i].apparel?.WornApparel;
                if (worn == null)
                    continue;
                for (int j = 0; j < worn.Count; j++)
                    CountStuff(votes, worn[j]);
            }
            ThingDef best = null;
            int bestCount = 0;
            foreach (KeyValuePair<ThingDef, int> kv in votes)
            {
                if (kv.Value > bestCount)
                {
                    bestCount = kv.Value;
                    best = kv.Key;
                }
            }
            return best;
        }

        private static void CountStuff(Dictionary<ThingDef, int> votes, ThingWithComps t)
        {
            ThingDef stuff = t?.Stuff;
            if (stuff == null)
                return;
            votes.TryGetValue(stuff, out int n);
            votes[stuff] = n + 1;
        }

        // ==================== 布局 ====================

        /// <summary>找布局中心：优先地图中心附近、矩形内大半可建造的格。</summary>
        private static IntVec3 FindLayoutCenter(Map map, int half)
        {
            IntVec3 center;
            if (RCellFinder.TryFindRandomCellNearTheCenterOfTheMapWith(
                c => RectBuildableRatio(map, CellRect.CenteredOn(c, half + 1)) >= 0.5f, map, out center))
                return center;
            return map.Center;
        }

        private static float RectBuildableRatio(Map map, CellRect rect)
        {
            int total = 0;
            int ok = 0;
            foreach (IntVec3 c in rect)
            {
                if (!c.InBounds(map))
                    continue;
                total++;
                if (CanPlaceBuilding(map, c, ThingDefOf.Wall))
                    ok++;
            }
            return total == 0 ? 0f : (float)ok / total;
        }

        /// <summary>通用建筑落位判定：界内 + 地形承载 + 无既有建筑/山体。</summary>
        private static bool CanPlaceBuilding(Map map, IntVec3 cell, ThingDef def)
        {
            if (!cell.InBounds(map))
                return false;
            if (cell.GetFirstBuilding(map) != null || cell.GetEdifice(map) != null)
                return false;
            if (def != null && def.terrainAffordanceNeeded != null)
            {
                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain == null || terrain.affordances == null
                    || !terrain.affordances.Contains(def.terrainAffordanceNeeded))
                    return false;
            }
            return true;
        }

        /// <summary>生成建筑（失败返回 null，静默）；stuff 仅 madeFromStuff 时使用；faction 非空且可持阵营时挂派系。</summary>
        private static Thing TrySpawnBuilding(Map map, ThingDef def, ThingDef stuff, IntVec3 cell, Rot4 rot, Faction faction)
        {
            if (def == null || !CanPlaceBuilding(map, cell, def))
                return null;
            Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff : null);
            if (thing == null)
                return null;
            GenSpawn.Spawn(thing, cell, map, rot);
            if (faction != null && thing.def.CanHaveFaction)
                thing.SetFaction(faction);
            return thing;
        }

        /// <summary>外墙围合（1~2 处入口豁口；中立无阵营）。返回入口外侧格与内侧哨位格。</summary>
        private static void BuildWalls(Map map, IntVec3 center, int half, ThingDef wallDef, ThingDef stuff,
            DungeonLayoutExtension layout, out List<IntVec3> entranceCells, out List<IntVec3> innerGateCells)
        {
            entranceCells = new List<IntVec3>();
            innerGateCells = new List<IntVec3>();
            CellRect ring = CellRect.CenteredOn(center, half);
            // 选 1~2 个入口：随机边 + 边上随机 2 格豁口（避开角部）
            int entranceCount = Mathf.Clamp(layout.entranceCountRange.RandomInRange, 1, 4);
            List<int> sides = new List<int> { 0, 1, 2, 3 }; // 0=北 1=东 2=南 3=西
            for (int k = sides.Count - 1; k > 0; k--)
            {
                int j = Rand.RangeInclusive(0, k);
                (sides[k], sides[j]) = (sides[j], sides[k]);
            }
            HashSet<IntVec3> gaps = new HashSet<IntVec3>();
            for (int i = 0; i < Mathf.Min(entranceCount, sides.Count); i++)
            {
                int side = sides[i];
                int offset = Rand.RangeInclusive(-half + 2, half - 3);
                IntVec3 gapCell = SideCell(center, half, side, offset);
                IntVec3 gapCell2 = SideCell(center, half, side, offset + 1);
                gaps.Add(gapCell);
                gaps.Add(gapCell2);
                IntVec3 outward = SideNormal(side);
                entranceCells.Add(gapCell + outward);
                innerGateCells.Add(gapCell - outward * 2);
            }
            foreach (IntVec3 cell in ring.EdgeCells)
            {
                if (gaps.Contains(cell))
                    continue;
                TrySpawnBuilding(map, wallDef, stuff, cell, Rot4.North, null);
            }
        }

        /// <summary>某条边上距中心偏移 offset 的外墙格。</summary>
        private static IntVec3 SideCell(IntVec3 center, int half, int side, int offset)
        {
            switch (side)
            {
                case 0: return center + new IntVec3(offset, 0, half);
                case 1: return center + new IntVec3(half, 0, offset);
                case 2: return center + new IntVec3(offset, 0, -half);
                default: return center + new IntVec3(-half, 0, offset);
            }
        }

        private static IntVec3 SideNormal(int side)
        {
            switch (side)
            {
                case 0: return new IntVec3(0, 0, 1);
                case 1: return new IntVec3(1, 0, 0);
                case 2: return new IntVec3(0, 0, -1);
                default: return new IntVec3(-1, 0, 0);
            }
        }

        /// <summary>奖励库房：墙 + 一扇门（门挂宿主派系，§4.3）。返回内部区域。</summary>
        private static CellRect BuildVault(Map map, IntVec3 center, int vaultHalf, ThingDef wallDef,
            ThingDef stuff, DungeonLayoutExtension layout, Faction faction)
        {
            CellRect interior = CellRect.CenteredOn(center, vaultHalf);
            CellRect ring = CellRect.CenteredOn(center, vaultHalf + 1);
            ThingDef doorDef = layout.ResolveDoorDef();
            int doorSide = Rand.RangeInclusive(0, 3);
            IntVec3 doorCell = SideCell(center, vaultHalf + 1, doorSide, 0);
            foreach (IntVec3 cell in ring.EdgeCells)
            {
                if (cell == doorCell)
                {
                    if (doorDef != null)
                        TrySpawnBuilding(map, doorDef, GenStuff.DefaultStuffFor(doorDef), cell, Rot4.North, faction);
                    continue;
                }
                TrySpawnBuilding(map, wallDef, stuff, cell, Rot4.North, null);
            }
            return interior;
        }

        /// <summary>守卫哨位：入口哨位 + 环内随机哨位；每哨位 2~3 掩体（贴墙内侧）+ 可选炮塔（靠内一格）。
        /// 炮塔数量受工事预算约束；返回是否生成了需供电炮塔，输出哨位格供守卫落位。</summary>
        private static bool BuildPosts(Map map, IntVec3 center, int half, DungeonLayoutExtension layout,
            Faction faction, ThingDef coverStuff, List<IntVec3> entranceCells, List<IntVec3> innerGateCells,
            float fortBudget, out List<IntVec3> postCells)
        {
            postCells = new List<IntVec3>();
            bool poweredTurret = false;
            float budgetLeftMV = Mathf.Max(0f, DungeonSiteGen.SanitizeBudget(fortBudget)) * FortMarketValuePerThreatPoint;
            int postCount = Mathf.Max(layout.postCountRange.RandomInRange, entranceCells.Count);
            // 哨位锚点：入口内侧哨位优先，其余沿环内侧随机
            List<IntVec3> anchors = new List<IntVec3>(innerGateCells);
            int guard = 0;
            while (anchors.Count < postCount && guard++ < 40)
            {
                int side = Rand.RangeInclusive(0, 3);
                int offset = Rand.RangeInclusive(-half + 3, half - 3);
                IntVec3 anchor = SideCell(center, half - 2, side, offset);
                bool tooClose = false;
                foreach (IntVec3 a in anchors)
                {
                    if ((a - anchor).LengthManhattan < 4)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (!tooClose)
                    anchors.Add(anchor);
            }
            ThingDef coverDef = layout.ResolveWeighted(layout.coverDefs) ?? ThingDefOf.Sandbags;
            for (int i = 0; i < anchors.Count; i++)
            {
                IntVec3 anchor = anchors[i];
                IntVec3 outward = anchor - center;
                // 沿墙方向的切线（掩体横排）
                IntVec3 tangent = Mathf.Abs(outward.x) > Mathf.Abs(outward.z)
                    ? new IntVec3(0, 0, 1)
                    : new IntVec3(1, 0, 0);
                int coverCount = Rand.RangeInclusive(2, 3);
                for (int k = 0; k < coverCount; k++)
                {
                    IntVec3 coverCell = anchor + tangent * (k - 1);
                    TrySpawnBuilding(map, coverDef, coverStuff, coverCell, Rot4.North, null);
                }
                postCells.Add(anchor);
                // 炮塔放掩体靠内一格（朝向远离中心 = 朝外）；每次按剩余市价预算重抽买得起的炮塔，摆放成功才扣账
                if (budgetLeftMV < 10f)
                    break;
                TurretCandidate turret = TryPickTurret(layout, faction, budgetLeftMV);
                if (turret == null)
                    continue;
                IntVec3 inward = new IntVec3(-System.Math.Sign(outward.x), 0, -System.Math.Sign(outward.z));
                IntVec3 turretCell = anchor + inward * 2;
                Rot4 face = outward.x > 0 ? Rot4.East
                    : outward.x < 0 ? Rot4.West
                    : outward.z > 0 ? Rot4.North : Rot4.South;
                if (TrySpawnBuilding(map, turret.def,
                    turret.def.MadeFromStuff ? GenStuff.DefaultStuffFor(turret.def) : null,
                    turretCell, face, faction) != null)
                {
                    budgetLeftMV = Mathf.Max(0f, budgetLeftMV - turret.costMarketValue);
                    if (turret.needsPower)
                        poweredTurret = true;
                }
            }
            return poweredTurret;
        }

        /// <summary>照明点缀（默认火把，生成时补满燃料；挂宿主派系）。</summary>
        private static void BuildLights(Map map, IntVec3 center, int half, DungeonLayoutExtension layout, Faction faction)
        {
            ThingDef lightDef = layout.ResolveWeighted(layout.lightDefs);
            if (lightDef == null)
                lightDef = ThingDefOf.TorchLamp;
            if (lightDef == null)
                return;
            int lightCount = Rand.RangeInclusive(3, 5);
            for (int i = 0; i < lightCount; i++)
            {
                IntVec3 cell = CellFinderLoose.RandomCellWith(
                    c => (c - center).LengthHorizontal <= half - 2 && (c - center).LengthHorizontal >= 3f
                        && c.Standable(map) && c.GetFirstBuilding(map) == null, map, 30);
                if (!cell.IsValid)
                    continue;
                Thing lamp = TrySpawnBuilding(map, lightDef,
                    lightDef.MadeFromStuff ? GenStuff.DefaultStuffFor(lightDef) : null, cell, Rot4.North, faction);
                CompRefuelable fuel = lamp?.TryGetComp<CompRefuelable>();
                if (fuel != null)
                    fuel.Refuel(fuel.Props.fuelCapacity);
            }
        }

        // ==================== 玩家蓝图 ====================

        /// <summary>
        /// 盖蓝图：按记录的偏移逐条落建筑（def 缺失静默跳过；炮塔挂宿主派系，其余中立；
        /// 材质缺失用 GenStuff 默认）。锚点条目不落成建筑，只把落点与配置记入 bossAnchors/guardAnchors。
        /// postCells 取炮塔/门格（无则中心）。返回是否生成了需供电建筑。
        /// </summary>
        private static bool StampBlueprint(Map map, DungeonBlueprint bp, IntVec3 center, Faction faction,
            out List<IntVec3> postCells, List<DungeonAnchorPoint> bossAnchors,
            List<DungeonAnchorPoint> guardAnchors)
        {
            postCells = new List<IntVec3>();
            bool needsPower = false;
            IntVec3 origin = center - new IntVec3(bp.width / 2, 0, bp.height / 2);
            for (int i = 0; i < bp.entries.Count; i++)
            {
                DungeonBlueprintEntry e = bp.entries[i];
                if (e == null || e.defName.NullOrEmpty())
                    continue;
                ThingDef bd = DefDatabase<ThingDef>.GetNamedSilentFail(e.defName);
                if (bd == null)
                    continue;
                // 锚点：不落成建筑，记录落点与配置（生成阶段按锚点生成指定生物）
                CompProperties_DungeonAnchor anchorProps = bd.GetCompProperties<CompProperties_DungeonAnchor>();
                if (anchorProps != null)
                {
                    DungeonAnchorPoint point = new DungeonAnchorPoint
                    {
                        Cell = origin + e.offset,
                        Config = e.anchorConfig,
                    };
                    if (anchorProps.kind == DungeonAnchorKind.Boss)
                        bossAnchors.Add(point);
                    else
                        guardAnchors.Add(point);
                    continue;
                }
                if (bd.building == null)
                    continue;
                ThingDef stuff = null;
                if (bd.MadeFromStuff)
                {
                    if (!e.stuffDefName.NullOrEmpty())
                        stuff = DefDatabase<ThingDef>.GetNamedSilentFail(e.stuffDefName);
                    if (stuff == null)
                        stuff = GenStuff.DefaultStuffFor(bd);
                }
                IntVec3 cell = origin + e.offset;
                bool isTurret = CanFactionOwnAutoTurret(bd);
                Thing spawned = TrySpawnBuilding(map, bd, stuff, cell, new Rot4(e.rot), isTurret ? faction : null);
                if (spawned == null)
                    continue;
                if (isTurret || spawned is Building_Door)
                    postCells.Add(cell);
                if (bd.HasComp(typeof(CompPowerTrader)))
                    needsPower = true;
                // 燃料灯具生成时补满（与程序化布局一致）
                CompRefuelable fuel = spawned.TryGetComp<CompRefuelable>();
                if (fuel != null)
                    fuel.Refuel(fuel.Props.fuelCapacity);
            }
            if (postCells.Count == 0)
                postCells.Add(center);
            return needsPower;
        }

        // ==================== 城市废墟增强盖章 ====================

        /// <summary>
        /// 盖城市废墟/扩展蓝图：清理布局矩形内岩石/植物/无派系岩体与旧屋顶，铺地形/屋顶/物件并还原属性。
        /// 只使用地图：剥离跨层传送门与物料电梯（入口可原位换封死楼梯装饰）、不生成 AUR 原生 Lootbox（原位记为 MMT 奖励落点）、
        /// 忽略 AUR faction/pawns（仅炮塔挂宿主派系，其余中立），不生成全图迷雾。
        /// </summary>
        private bool StampUrbanRuinsBlueprint(Map map, DungeonBlueprint bp, DungeonLayoutExtension layout,
            Faction faction, StockpileRewardExtension rewardExt, int tier, out List<IntVec3> postCells,
            out IntVec3 center, out int half, out List<IntVec3> indoorCells,
            List<DungeonAnchorPoint> bossAnchors, List<DungeonAnchorPoint> guardAnchors)
        {
            postCells = new List<IntVec3>();
            indoorCells = new List<IntVec3>();
            int margin = Mathf.Max(2, layout.urbanRuinsMargin);
            IntVec3 origin = map.Center - new IntVec3(bp.width / 2, 0, bp.height / 2);
            int minOx = margin, maxOx = map.Size.x - margin - bp.width;
            int minOz = margin, maxOz = map.Size.z - margin - bp.height;
            int ox = maxOx >= minOx ? Mathf.Clamp(origin.x, minOx, maxOx) : origin.x;
            int oz = maxOz >= minOz ? Mathf.Clamp(origin.z, minOz, maxOz) : origin.z;
            origin = new IntVec3(ox, 0, oz);
            center = origin + new IntVec3(bp.width / 2, 0, bp.height / 2);
            half = Mathf.Max(8, Mathf.Max(bp.width, bp.height) / 2);

            CellRect rect = new CellRect(origin.x, origin.z, bp.width, bp.height);
            // 1. 预处理清场（先于铺地形/生成建筑）：移除旧屋顶；只清污垢、植物、矿体与无派系岩体，绝不误伤带派系建筑（如机械集群回退）
            List<Thing> toDestroy = new List<Thing>();
            foreach (IntVec3 c in rect)
            {
                if (!c.InBounds(map))
                    continue;
                if (map.roofGrid.RoofAt(c) != null)
                    map.roofGrid.SetRoof(c, null);
                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t is Filth || t is Plant || t.def.mineable)
                        toDestroy.Add(t);
                    else if (t is Building b && b.Faction == null && t.def.building != null && t.def.building.isEdifice)
                        toDestroy.Add(t);
                }
            }
            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (!toDestroy[i].Destroyed)
                    toDestroy[i].Destroy(DestroyMode.Vanish);
            }

            // 2. 铺地形
            if (bp.terrainGroups != null)
            {
                for (int g = 0; g < bp.terrainGroups.Count; g++)
                {
                    DungeonBlueprintCellGroup group = bp.terrainGroups[g];
                    if (group == null || group.cells == null)
                        continue;
                    TerrainDef td = DefDatabase<TerrainDef>.GetNamedSilentFail(group.defName);
                    if (td == null)
                        continue;
                    for (int c = 0; c < group.cells.Count; c++)
                    {
                        IntVec3 cell = origin + group.cells[c];
                        if (cell.InBounds(map))
                            map.terrainGrid.SetTerrain(cell, td);
                    }
                }
            }

            // 3. 物件逐条生成
            List<IntVec3> rewardDropCells = new List<IntVec3>();
            ThingDef portalRepl = layout.urbanRuinsPortalReplacementDefName.NullOrEmpty()
                ? null : DefDatabase<ThingDef>.GetNamedSilentFail(layout.urbanRuinsPortalReplacementDefName);
            if (portalRepl != null && DungeonUrbanRuinsBridge.IsCrossLayerPortalOrElevator(portalRepl, layout))
                portalRepl = null;
            int spawned = 0, skipped = 0;
            for (int i = 0; i < bp.entries.Count; i++)
            {
                DungeonBlueprintEntry e = bp.entries[i];
                if (e == null || e.defName.NullOrEmpty())
                    continue;
                ThingDef bd = DefDatabase<ThingDef>.GetNamedSilentFail(e.defName);
                if (bd == null)
                {
                    skipped++;
                    continue;
                }
                IntVec3 cell = origin + e.offset;
                if (!cell.InBounds(map))
                {
                    skipped++;
                    continue;
                }
                CompProperties_DungeonAnchor anchorProps = bd.GetCompProperties<CompProperties_DungeonAnchor>();
                if (anchorProps != null)
                {
                    DungeonAnchorPoint point = new DungeonAnchorPoint { Cell = cell, Config = e.anchorConfig };
                    if (anchorProps.kind == DungeonAnchorKind.Boss)
                        bossAnchors.Add(point);
                    else
                        guardAnchors.Add(point);
                    continue;
                }
                if (DungeonUrbanRuinsBridge.IsSkipThing(bd, layout))
                    continue;
                if (DungeonUrbanRuinsBridge.IsCrossLayerPortalOrElevator(bd, layout))
                {
                    if (typeof(MapPortal).IsAssignableFrom(bd.thingClass) && portalRepl != null
                        && IsUrbanFootprintFree(map, cell, Rot4.North, portalRepl))
                    {
                        ThingDef ps = portalRepl.MadeFromStuff ? GenStuff.DefaultStuffFor(portalRepl) : null;
                        Thing repl = ThingMaker.MakeThing(portalRepl, ps);
                        if (repl != null)
                        {
                            GenSpawn.Spawn(repl, cell, map, Rot4.North);
                            if (repl.def.CanHaveFaction)
                                repl.SetFaction(null);
                        }
                    }
                    continue;
                }
                if (DungeonUrbanRuinsBridge.IsAurLootbox(bd))
                {
                    rewardDropCells.Add(cell);
                    continue;
                }

                Rot4 rot = new Rot4(e.rot);
                if (!IsUrbanFootprintFree(map, cell, rot, bd))
                {
                    skipped++;
                    continue;
                }
                ThingDef stuff = null;
                if (bd.MadeFromStuff)
                {
                    if (!e.stuffDefName.NullOrEmpty())
                        stuff = DefDatabase<ThingDef>.GetNamedSilentFail(e.stuffDefName);
                    if (stuff == null)
                        stuff = GenStuff.DefaultStuffFor(bd);
                }
                Thing thing = ThingMaker.MakeThing(bd, stuff);
                if (thing == null)
                {
                    skipped++;
                    continue;
                }
                if (e.count > 1 && bd.stackLimit > 1)
                    thing.stackCount = Mathf.Min(bd.stackLimit, e.count);
                Thing result = GenSpawn.Spawn(thing, cell, map, rot);
                Thing placed = result != null ? result : thing;
                bool isTurret = CanFactionOwnAutoTurret(bd);
                if (placed.def.CanHaveFaction)
                    placed.SetFaction(isTurret ? faction : null);

                if (e.hitPoints > 0)
                    placed.HitPoints = Mathf.Max(1, Mathf.Min(placed.MaxHitPoints, e.hitPoints));
                if (e.growth >= 0f && placed is Plant plant)
                    plant.Growth = Mathf.Clamp01(e.growth);
                if (e.storedEnergy > 0f)
                    DungeonUrbanRuinsBridge.TrySetBatteryEnergy(placed.TryGetComp<CompPowerBattery>(), e.storedEnergy);
                if (e.quality >= 0)
                    placed.TryGetComp<CompQuality>()?.SetQuality((QualityCategory)e.quality, ArtGenerationContext.Colony);
                if (!e.colorDefName.NullOrEmpty())
                {
                    ColorDef cd = DefDatabase<ColorDef>.GetNamedSilentFail(e.colorDefName);
                    CompColorable cc = placed.TryGetComp<CompColorable>();
                    if (cd != null && cc != null)
                        cc.SetColor(cd.color);
                }

                if (placed is Building_Door)
                    postCells.Add(cell);
                CompRefuelable fuel = placed.TryGetComp<CompRefuelable>();
                if (fuel != null)
                    fuel.Refuel(fuel.Props.fuelCapacity);
                spawned++;
            }

            // 4. 铺屋顶（厚岩顶映射为建造屋顶，避免城市废墟屋顶坍塌机制触发）
            if (bp.roofGroups != null)
            {
                RoofDef constructedRoof = DefDatabase<RoofDef>.GetNamedSilentFail("RoofConstructed");
                for (int g = 0; g < bp.roofGroups.Count; g++)
                {
                    DungeonBlueprintCellGroup group = bp.roofGroups[g];
                    if (group == null || group.cells == null)
                        continue;
                    RoofDef rd = group.defName == "RoofRockThick"
                        ? constructedRoof
                        : DefDatabase<RoofDef>.GetNamedSilentFail(group.defName);
                    if (rd == null)
                        continue;
                    for (int c = 0; c < group.cells.Count; c++)
                    {
                        IntVec3 cell = origin + group.cells[c];
                        if (cell.InBounds(map))
                            map.roofGrid.SetRoof(cell, rd);
                    }
                }
            }

            // 5. 室内可站立空格池（有屋顶、可站立、无建筑）：守卫/Boss/奖励只落在废墟房间内部，不散到街道泥地
            indoorCells = new List<IntVec3>();
            foreach (IntVec3 c in rect)
            {
                if (c.InBounds(map) && c.Roofed(map) && c.Standable(map) && c.GetFirstBuilding(map) == null)
                    indoorCells.Add(c);
            }

            // 布局中心校正为最近可达的室内格（几何中心可能落在墙/家具上，导致 Lord/Boss 驻守点错位）
            if (indoorCells.Count > 0)
            {
                IntVec3 geoCenter = origin + new IntVec3(bp.width / 2, 0, bp.height / 2);
                IntVec3 indoorCenter;
                if (CellFinder.TryFindRandomSpawnCellForPawnNear(geoCenter, map, out indoorCenter, 20,
                    c => c.Roofed(map) && c.GetFirstBuilding(map) == null))
                    center = indoorCenter;
                else
                    center = indoorCells[Rand.Range(0, indoorCells.Count)];
            }

            // 守卫哨位：优先室内格池（间距≥4格分散到各房间），室内池为空才回退门格
            if (indoorCells.Count > 0)
            {
                List<IntVec3> shuffled = new List<IntVec3>(indoorCells);
                ShuffleInPlace(shuffled);
                List<IntVec3> picked = new List<IntVec3>();
                for (int pass = 0; pass < 2 && picked.Count < 24; pass++)
                {
                    int minDistSq = pass == 0 ? 16 : 1;
                    for (int i = 0; i < shuffled.Count && picked.Count < 24; i++)
                    {
                        IntVec3 c = shuffled[i];
                        bool tooClose = false;
                        for (int p = 0; p < picked.Count; p++)
                        {
                            int dx = picked[p].x - c.x, dz = picked[p].z - c.z;
                            if (dx * dx + dz * dz < minDistSq)
                            {
                                tooClose = true;
                                break;
                            }
                        }
                        if (!tooClose)
                            picked.Add(c);
                    }
                }
                if (picked.Count > 0)
                    postCells = picked;
            }
            if (postCells.Count == 0)
            {
                List<IntVec3> open = new List<IntVec3>();
                foreach (IntVec3 c in rect)
                {
                    if (c.InBounds(map) && c.Standable(map) && c.GetFirstBuilding(map) == null)
                        open.Add(c);
                }
                for (int i = 0; i < Mathf.Min(32, open.Count); i++)
                    postCells.Add(open.RandomElement());
                if (postCells.Count == 0)
                    postCells.Add(center);
            }

            // 6. MMT 奖励落点：原 AUR 箱子落点收拢进室内（露天箱位移到附近室内格），并用室内格池补足去重，
            // 保证全部奖励只投在废墟室内，不再散落在野外泥地
            List<IntVec3> indoorDrops = new List<IntVec3>();
            HashSet<IntVec3> dropSet = new HashSet<IntVec3>();
            for (int i = 0; i < rewardDropCells.Count; i++)
            {
                IntVec3 c = rewardDropCells[i];
                if (!c.InBounds(map))
                    continue;
                IntVec3 target;
                bool ok = c.Roofed(map) && c.Standable(map) && c.GetFirstBuilding(map) == null;
                if (ok)
                    target = c;
                else
                    ok = CellFinder.TryFindRandomSpawnCellForPawnNear(c, map, out target, 10,
                        fc => fc.Roofed(map) && fc.GetFirstBuilding(map) == null);
                if (ok && dropSet.Add(target))
                    indoorDrops.Add(target);
            }
            if (indoorCells.Count > 0)
            {
                List<IntVec3> pad = new List<IntVec3>(indoorCells);
                ShuffleInPlace(pad);
                for (int i = 0; i < pad.Count; i++)
                {
                    if (dropSet.Add(pad[i]))
                        indoorDrops.Add(pad[i]);
                }
            }
            rewardDropCells = indoorDrops;

            // 7. MMT 奖励（优先投在原 AUR 箱子原位的室内格，其次其余室内空格）
            int rewardHalf = Mathf.Max(2, Mathf.Min(half, 70));
            SpawnRewards(map, CellRect.CenteredOn(center, rewardHalf), rewardExt, tier, -1, rewardDropCells);

            Log.Message("[MMT] 城市废墟布局「" + (bp.label ?? bp.name) + "」已生成：成功 " + spawned
                + " 件，尺寸/重叠跳过 " + skipped + "，室内格池 " + indoorCells.Count
                + "，战利品落点 " + rewardDropCells.Count);
            // 不触发原版 GenStep_Power：它会在废墟外泥地上随机另盖一间独立发电小屋（且电缆接不到房内炮塔）
            return false;
        }

        /// <summary>增强盖章落位判定：footprint 全格界内、无冲突建筑/岩体/植物且满足地形承载。</summary>
        private static bool IsUrbanFootprintFree(Map map, IntVec3 cell, Rot4 rot, ThingDef bd)
        {
            if (bd == null || !cell.InBounds(map))
                return false;
            bool isBuilding = bd.building != null || bd.Fillage != FillCategory.None;
            CellRect fp = GenAdj.OccupiedRect(cell, rot, bd.size);
            foreach (IntVec3 fc in fp)
            {
                if (!fc.InBounds(map))
                    return false;
                if (isBuilding)
                {
                    if (fc.GetFirstBuilding(map) != null)
                        return false;
                }
                else if (fc.GetEdifice(map) != null)
                    return false;
                if (bd.thingClass != null && typeof(Plant).IsAssignableFrom(bd.thingClass) && fc.GetPlant(map) != null)
                    return false;
            }
            if (bd.terrainAffordanceNeeded != null)
            {
                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain == null || terrain.affordances == null || !terrain.affordances.Contains(bd.terrainAffordanceNeeded))
                    return false;
            }
            return true;
        }

        // ==================== 奖励 ====================

        /// <summary>奖励堆 + 装备箱（§3.1/§3.2）：静态堆全档位，tieredRewards/gearRewards 走共享分档生成。</summary>
        private void SpawnRewards(Map map, CellRect interior, StockpileRewardExtension ext, int tier,
            int snapshotTier = -1, List<IntVec3> preferredCells = null)
        {
            if (ext == null)
                return;
            List<IntVec3> cells = new List<IntVec3>();
            if (preferredCells != null)
            {
                for (int i = 0; i < preferredCells.Count; i++)
                {
                    IntVec3 c = preferredCells[i];
                    if (c.InBounds(map) && c.Standable(map))
                        cells.Add(c);
                }
            }
            if (cells.Count == 0)
            {
                foreach (IntVec3 c in interior)
                {
                    if (c.InBounds(map) && c.Standable(map) && c.GetFirstBuilding(map) == null)
                        cells.Add(c);
                }
            }
            IntVec3 fallback = cells.Count > 0 ? cells[0] : map.Center;
            if (ext.rewards != null)
            {
                foreach (ThingDefCountRangeClass reward in ext.rewards)
                {
                    if (reward?.thingDef == null)
                        continue;
                    int count = reward.countRange.RandomInRange;
                    if (count <= 0)
                        continue;
                    Thing stack = ThingMaker.MakeThing(reward.thingDef);
                    stack.stackCount = count;
                    GenSpawn.Spawn(stack, PickCell(cells, fallback), map);
                }
            }
            DungeonRewardGen.SpawnTiered(map, ext, tier, c => PickCell(cells, c), fallback,
                snapshotTier >= 0 ? snapshotTier : DungeonRewardGen.SnapshotTierIndex(map, def));
            CollectibleLoot.SpawnDungeonBonus(map, tier, cells.Count > 0 ? cells : new List<IntVec3> { fallback });
        }

        private static IntVec3 PickCell(List<IntVec3> cells, IntVec3 fallback)
        {
            if (cells == null || cells.Count == 0)
                return fallback;
            int idx = Rand.RangeInclusive(0, cells.Count - 1);
            IntVec3 cell = cells[idx];
            cells.RemoveAt(idx);
            return cell;
        }
    }

    /// <summary>
    /// 装备箱生成（§3.2）：武器走 PawnWeaponGenerator.AllWeaponPairs（含 mod 武器，
    /// 沿用原版技术等级过滤思路，≤ 玩家科技等级）；防具扫全库 IsApparel。
    /// 品质按档位地板/天花板掷点，强化/附魔走 LootRoll.RollPlayerReward（lootTier 直接对应玩家奖励 Band 1~5）。
    /// </summary>
    public static class DungeonGearGen
    {
        /// <summary>生成一件随机强化/附魔装备（品质在地板~天花板间均匀，掷点失败/无候选静默返回 null）。</summary>
        public static ThingWithComps Generate(DungeonGearKind kind, int lootTier, QualityCategory qMin, QualityCategory qMax)
        {
            TechLevel cap = TechLevel.Spacer;
            Faction player = Faction.OfPlayerSilentFail;
            if (player != null)
                cap = player.def.techLevel;
            bool wantWeapon = kind == DungeonGearKind.Weapon
                || (kind == DungeonGearKind.Any && Rand.Bool);
            ThingStuffPair pair = wantWeapon ? PickWeapon(cap) : PickApparel(cap);
            if (pair.thing == null && kind == DungeonGearKind.Any)
            {
                // 一类池空时换另一类（Any 语义兜底）
                pair = wantWeapon ? PickApparel(cap) : PickWeapon(cap);
            }
            if (pair.thing == null)
                return null;
            ThingWithComps gear = (ThingWithComps)ThingMaker.MakeThing(pair.thing, pair.stuff);
            QualityCategory q = (QualityCategory)Rand.RangeInclusive((int)qMin, (int)qMax);
            gear.TryGetComp<CompQuality>()?.SetQuality(q, ArtGenerationContext.Colony);
            // 玩家奖励装备走独立玩家战利品掷点（lootTier 即奖励 Band 1~5），不再误用敌人位阶概率表
            LootRoll.RollPlayerReward(gear, Mathf.Clamp(lootTier, 1, 5));
            return gear;
        }

        /// <summary>武器：原版全武器对（武器×材料）按科技等级过滤，权重沿用 commonality。</summary>
        private static ThingStuffPair PickWeapon(TechLevel cap)
        {
            List<ThingStuffPair> all = PawnWeaponGenerator.AllWeaponPairs;
            List<Pair<ThingStuffPair, float>> valid = new List<Pair<ThingStuffPair, float>>();
            for (int i = 0; i < all.Count; i++)
            {
                ThingStuffPair w = all[i];
                if ((int)w.thing.techLevel > (int)cap || w.thing.destroyOnDrop)
                    continue;
                if (w.stuff != null && !w.stuff.stuffProps.allowedInStuffGeneration)
                    continue;
                float weight = w.Commonality;
                if (weight <= 0f)
                    continue;
                valid.Add(new Pair<ThingStuffPair, float>(w, weight));
            }
            if (valid.Count == 0)
                return default(ThingStuffPair);
            return valid.RandomElementByWeight(p => p.Second).First;
        }

        // 防具候选缓存：Def 库加载后不变，按科技等级只扫一次（避免每件装备全库扫描）
        private static readonly Dictionary<TechLevel, List<Pair<ThingDef, float>>> apparelCache =
            new Dictionary<TechLevel, List<Pair<ThingDef, float>>>();

        /// <summary>防具：全库 IsApparel 过滤（含 mod 防具），权重 = generateCommonality（下限 0.05）。</summary>
        private static ThingStuffPair PickApparel(TechLevel cap)
        {
            List<Pair<ThingDef, float>> valid;
            if (!apparelCache.TryGetValue(cap, out valid))
            {
                valid = new List<Pair<ThingDef, float>>();
                foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (!d.IsApparel || (int)d.techLevel > (int)cap || d.destroyOnDrop || d.BaseMarketValue <= 0f)
                        continue;
                    if (d.apparel == null || d.apparel.bodyPartGroups.NullOrEmpty())
                        continue;
                    valid.Add(new Pair<ThingDef, float>(d, Mathf.Max(0.05f, d.generateCommonality)));
                }
                apparelCache[cap] = valid;
            }
            if (valid.Count == 0)
                return default(ThingStuffPair);
            ThingDef def = valid.RandomElementByWeight(p => p.Second).First;
            ThingDef stuff = def.MadeFromStuff ? GenStuff.RandomStuffByCommonalityFor(def, cap) : null;
            return new ThingStuffPair(def, stuff, 1f);
        }
    }
}
