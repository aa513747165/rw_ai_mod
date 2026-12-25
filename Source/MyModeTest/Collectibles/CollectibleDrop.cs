using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 超凡收藏稀有掉落：普通/精英/Boss 击杀、副本宝库、迷宫清层、世界 Boss、远古军械库。
    /// 全部渠道以殖民地 EDL 位阶 ≥ minDropTierIndex（默认 6 = S）为统一硬门槛，再按物品 minRank 过滤。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class CollectibleKillDropPatch
    {
        private static readonly HashSet<int> RecentIds = new HashSet<int>();
        private static readonly Queue<int> RecentOrder = new Queue<int>();

        public static void Postfix(Pawn __instance)
        {
            try
            {
                Pawn victim = __instance;
                if (victim == null || victim.RaceProps == null || victim.RaceProps.Animal)
                    return;
                if (victim.Faction == null || victim.Faction.IsPlayer)
                    return;
                Map map = victim.Corpse != null && victim.Corpse.Spawned ? victim.Corpse.Map : victim.Map;
                if (map == null || MMTMazeBridge.IsMazeMap(map))
                    return;
                if (!ClaimOnce(victim.thingIDNumber))
                    return;

                MMT_CollectibleConfigDef cfg = MMT_CollectibleConfigDef.Current;
                if (!CollectibleLoot.PassEdlGate(out int tier, cfg.minDropTierIndex))
                    return;

                IntVec3 cell = victim.Corpse != null && victim.Corpse.Spawned ? victim.Corpse.PositionHeld : victim.PositionHeld;
                if (!cell.IsValid)
                    cell = map.Center;
                IntVec3 placeCell = cell.InBounds(map) ? cell : map.Center;
                float factor = MMTSettings.Instance != null ? MMTSettings.Instance.collectibleDropChanceFactor : 1f;
                bool relicsOn = MMTSettings.Instance == null || MMTSettings.Instance.relicQuestsEnabled;
                bool collectiblesOn = MMTSettings.Instance == null || MMTSettings.Instance.collectiblesEnabled;

                int bossRank = EliteAffixUtil.BossRankOf(victim);
                if (bossRank >= 0)
                {
                    int idx = Mathf.Clamp(bossRank, 0, 8);
                    List<float> table = cfg.bossDropChancesByRank;
                    float chance = table != null && idx < table.Count ? table[idx] : 0f;
                    if (collectiblesOn && Rand.Chance(Mathf.Clamp01(chance * factor)))
                    {
                        Thing c = CollectibleLoot.RollCollectible(CollectibleSource.Boss, tier);
                        if (c != null)
                            GenPlace.TryPlaceThing(c, placeCell, map, ThingPlaceMode.Near);
                    }
                    if (relicsOn && Rand.Chance(Mathf.Clamp01(cfg.bossClueChance)))
                    {
                        Thing clue = CollectibleLoot.MakeClue(tier, bossRank >= 7 ? 0.67f : 0.5f);
                        if (clue != null)
                            GenPlace.TryPlaceThing(clue, placeCell, map, ThingPlaceMode.Near);
                    }
                    return;
                }

                bool elite = EliteAffixUtil.AffixesOf(victim).Count > 0;
                if (elite)
                {
                    if (collectiblesOn && Rand.Chance(Mathf.Clamp01(cfg.eliteCollectibleChance * factor)))
                    {
                        Thing c = CollectibleLoot.RollCollectible(CollectibleSource.Elite, tier);
                        if (c != null)
                            GenPlace.TryPlaceThing(c, placeCell, map, ThingPlaceMode.Near);
                    }
                    if (relicsOn && Rand.Chance(Mathf.Clamp01(cfg.eliteClueChance)))
                    {
                        Thing clue = CollectibleLoot.MakeClue(tier, tier >= 7 ? 0.5f : 0.1f);
                        if (clue != null)
                            GenPlace.TryPlaceThing(clue, placeCell, map, ThingPlaceMode.Near);
                    }
                    return;
                }

                if (victim.RaceProps.Humanlike)
                {
                    if (collectiblesOn && Rand.Chance(Mathf.Clamp01(cfg.normalEnemyCollectibleChance * factor)))
                    {
                        Thing c = CollectibleLoot.RollCollectible(CollectibleSource.NormalEnemy, tier);
                        if (c != null)
                            GenPlace.TryPlaceThing(c, placeCell, map, ThingPlaceMode.Near);
                    }
                    if (relicsOn && Rand.Chance(Mathf.Clamp01(cfg.normalEnemyClueChance)))
                    {
                        Thing clue = CollectibleLoot.MakeClue(tier, 0f);
                        if (clue != null)
                            GenPlace.TryPlaceThing(clue, placeCell, map, ThingPlaceMode.Near);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Log.Warning("[MMT] 超凡收藏击杀掉落异常：" + ex.Message);
            }
        }

        private static bool ClaimOnce(int id)
        {
            if (RecentIds.Contains(id))
                return false;
            RecentIds.Add(id);
            RecentOrder.Enqueue(id);
            while (RecentOrder.Count > 4096)
                RecentIds.Remove(RecentOrder.Dequeue());
            return true;
        }
    }

    public static class CollectibleLoot
    {
        private static List<ThingDef> vialPoolCache;
        private static List<ThingDef> implantPoolCache;
        private static Dictionary<GeneDef, ThingDef> vialByGene;
        private static List<ThingDef> relicPoolCache;
        private static ThingDef clueCommonCache;
        private static ThingDef clueAncientCache;

        private static void EnsurePools()
        {
            if (vialPoolCache != null && implantPoolCache != null && relicPoolCache != null && vialByGene != null)
                return;
            vialPoolCache = new List<ThingDef>();
            implantPoolCache = new List<ThingDef>();
            relicPoolCache = new List<ThingDef>();
            vialByGene = new Dictionary<GeneDef, ThingDef>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                MMTCollectibleExtension ext = def.GetModExtension<MMTCollectibleExtension>();
                if (ext == null)
                    continue;
                switch (ext.collectibleKind)
                {
                    case 1:
                        if (ModsConfig.BiotechActive && ext.geneDef != null)
                        {
                            vialPoolCache.Add(def);
                            vialByGene[ext.geneDef] = def;
                        }
                        break;
                    case 2:
                        implantPoolCache.Add(def);
                        break;
                    case 3:
                        relicPoolCache.Add(def);
                        break;
                }
            }
            clueCommonCache = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_RelicClueCommon");
            clueAncientCache = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_RelicClueAncient");
        }

        public static ThingDef VialForGene(GeneDef geneDef)
        {
            if (geneDef == null)
                return null;
            EnsurePools();
            return vialByGene.TryGetValue(geneDef, out ThingDef def) ? def : null;
        }

        public static bool PassEdlGate(out int tierIndex, int minRankIndex)
        {
            tierIndex = 0;
            if (MMTSettings.Instance != null && !MMTSettings.Instance.collectiblesEnabled)
                return false;
            Map home = Find.AnyPlayerHomeMap;
            if (home == null)
                return false;
            tierIndex = ProgressionProfile.TierOf(home).tierIndex;
            return tierIndex >= minRankIndex;
        }

        public static Thing RollCollectible(CollectibleSource source, int currentTier)
        {
            EnsurePools();
            MMT_CollectibleConfigDef cfg = MMT_CollectibleConfigDef.Current;
            List<ThingDef> vials = new List<ThingDef>();
            List<float> vialWeights = new List<float>();
            List<ThingDef> implants = new List<ThingDef>();
            List<float> implantWeights = new List<float>();
            float vialTotal = 0f;
            float implantTotal = 0f;

            foreach (ThingDef d in vialPoolCache)
            {
                MMTCollectibleExtension ext = d.GetModExtension<MMTCollectibleExtension>();
                float w = ext != null ? ext.WeightFor(source) : 1f;
                if (ext != null && ext.minRank <= currentTier && w > 0f)
                {
                    vials.Add(d);
                    vialWeights.Add(w);
                    vialTotal += w * Mathf.Max(0f, cfg.genePoolWeight);
                }
            }
            foreach (ThingDef d in implantPoolCache)
            {
                MMTCollectibleExtension ext = d.GetModExtension<MMTCollectibleExtension>();
                float w = ext != null ? ext.WeightFor(source) : 1f;
                if (ext != null && ext.minRank <= currentTier && w > 0f)
                {
                    implants.Add(d);
                    implantWeights.Add(w);
                    implantTotal += w * Mathf.Max(0f, cfg.implantPoolWeight);
                }
            }

            bool useVial = vials.Count > 0 && (implants.Count == 0 || Rand.Value * (vialTotal + implantTotal) < vialTotal);
            if (useVial)
                return MakeThingByWeighted(vials, vialWeights);
            if (implants.Count > 0)
                return MakeThingByWeighted(implants, implantWeights);
            if (vials.Count > 0)
                return MakeThingByWeighted(vials, vialWeights);
            return null;
        }

        private static Thing MakeThingByWeighted(List<ThingDef> defs, List<float> weights)
        {
            float sum = 0f;
            foreach (float w in weights) sum += w;
            float roll = Rand.Value * sum;
            ThingDef chosen = defs[defs.Count - 1];
            for (int i = 0; i < defs.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0f)
                {
                    chosen = defs[i];
                    break;
                }
            }
            return ThingMaker.MakeThing(chosen);
        }

        public static Thing MakeClue(int currentTier, float ancientFraction)
        {
            EnsurePools();
            bool ancient = ancientFraction > 0f && Rand.Chance(Mathf.Clamp01(ancientFraction)) && clueAncientCache != null;
            ThingDef def = ancient ? clueAncientCache : clueCommonCache;
            return def != null ? ThingMaker.MakeThing(def) : null;
        }

        public static ThingDef RollRelicForHunt(int relicTier, int currentTier)
        {
            EnsurePools();
            List<ThingDef> pool = new List<ThingDef>();
            List<float> weights = new List<float>();
            foreach (ThingDef d in relicPoolCache)
            {
                MMTCollectibleExtension ext = d.GetModExtension<MMTCollectibleExtension>();
                if (ext == null || ext.relicTier != relicTier || ext.minRank > currentTier)
                    continue;
                pool.Add(d);
                weights.Add(Mathf.Max(0.01f, ext.questWeight));
            }
            if (pool.Count == 0)
                return null;
            float sum = 0f;
            foreach (float w in weights) sum += w;
            float roll = Rand.Value * sum;
            for (int i = 0; i < pool.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0f)
                    return pool[i];
            }
            return pool[pool.Count - 1];
        }

        /// <summary>副本宝库附加掉落（不影响 tieredRewards，迷宫 BOSS 巢穴预算也不受影响）。</summary>
        public static void SpawnDungeonBonus(Map map, int tier, List<IntVec3> preferredCells)
        {
            if (map == null)
                return;
            MMT_CollectibleConfigDef cfg = MMT_CollectibleConfigDef.Current;
            if (tier < cfg.minDungeonTier)
                return;
            if (!PassEdlGate(out int currentTier, cfg.minDropTierIndex))
                return;
            float factor = MMTSettings.Instance != null ? MMTSettings.Instance.collectibleDropChanceFactor : 1f;
            bool relicsOn = MMTSettings.Instance == null || MMTSettings.Instance.relicQuestsEnabled;

            List<IntVec3> cells = new List<IntVec3>();
            if (preferredCells != null)
                foreach (IntVec3 c in preferredCells)
                    if (c.IsValid && c.InBounds(map) && c.Standable(map))
                        cells.Add(c);
            IntVec3 fallback = cells.Count > 0 ? cells[Rand.Range(0, cells.Count)] : map.Center;
            IntVec3 NextCell()
            {
                if (cells.Count == 0)
                    return fallback;
                int i = Rand.Range(0, cells.Count);
                IntVec3 c = cells[i];
                cells.RemoveAt(i);
                return c;
            }

            if (Rand.Chance(Mathf.Clamp01(cfg.dungeonCollectibleChance * factor)))
            {
                Thing item = RollCollectible(CollectibleSource.Dungeon, currentTier);
                if (item != null)
                    GenSpawn.Spawn(item, NextCell(), map);
            }
            if (relicsOn && Rand.Chance(Mathf.Clamp01(cfg.dungeonClueChance)))
            {
                Thing clue = MakeClue(currentTier, currentTier >= 7 ? 0.5f : 0f);
                if (clue != null)
                    GenSpawn.Spawn(clue, NextCell(), map);
            }
        }

        /// <summary>迷宫清层超凡收藏附加掉落（免预算开关关闭时不额外掉落，保持预算纯净）。</summary>
        public static void SpawnMazeFloorBonus(Map map, int floor, IntVec3 center, bool isBossLayer)
        {
            if (map == null)
                return;
            MMTSettings settings = MMTSettings.Instance;
            if (settings != null && (!settings.collectiblesEnabled || !settings.mazeCollectibleFreeOfBudget))
                return;
            MMT_CollectibleConfigDef cfg = MMT_CollectibleConfigDef.Current;
            if (!PassEdlGate(out int currentTier, cfg.minDropTierIndex))
                return;
            float factor = settings != null ? settings.collectibleDropChanceFactor : 1f;
            bool relicsOn = settings == null || settings.relicQuestsEnabled;
            IntVec3 place = center.IsValid && center.InBounds(map) ? center : map.Center;

            if (isBossLayer)
            {
                if (Rand.Chance(Mathf.Clamp01(cfg.mazeBossCollectibleChance * factor)))
                {
                    Thing item = RollCollectible(CollectibleSource.Maze, currentTier);
                    if (item != null)
                        GenPlace.TryPlaceThing(item, place, map, ThingPlaceMode.Near);
                }
                if (relicsOn && Rand.Chance(Mathf.Clamp01(cfg.mazeBossClueChance)))
                {
                    Thing clue = MakeClue(currentTier, floor >= 30 ? 0.5f : 0f);
                    if (clue != null)
                        GenPlace.TryPlaceThing(clue, place, map, ThingPlaceMode.Near);
                }
            }
            else
            {
                if (floor < cfg.mazeMinFloor)
                    return;
                int steps = Mathf.Max(0, (floor - cfg.mazeMinFloor) / 10);
                float chance = Mathf.Min(cfg.mazeFloorMaxChance, cfg.mazeFloorBaseChance + steps * cfg.mazeFloorStepPerTenFloors);
                if (Rand.Chance(Mathf.Clamp01(chance * factor)))
                {
                    Thing item = RollCollectible(CollectibleSource.Maze, currentTier);
                    if (item != null)
                        GenPlace.TryPlaceThing(item, place, map, ThingPlaceMode.Near);
                }
            }
        }

        public static void AppendWorldBossRewards(List<Thing> drops, Map map)
        {
            if (drops == null || map == null)
                return;
            MMT_CollectibleConfigDef cfg = MMT_CollectibleConfigDef.Current;
            if (!PassEdlGate(out int currentTier, cfg.minDropTierIndex))
                return;
            float factor = MMTSettings.Instance != null ? MMTSettings.Instance.collectibleDropChanceFactor : 1f;
            bool relicsOn = MMTSettings.Instance == null || MMTSettings.Instance.relicQuestsEnabled;
            if (Rand.Chance(Mathf.Clamp01(cfg.worldBossCollectibleChance * factor)))
            {
                Thing item = RollCollectible(CollectibleSource.WorldBoss, currentTier);
                if (item != null)
                    drops.Add(item);
            }
            if (relicsOn && Rand.Chance(Mathf.Clamp01(cfg.worldBossClueChance)))
            {
                Thing clue = MakeClue(currentTier, 0.5f);
                if (clue != null)
                    drops.Add(clue);
            }
        }

        public static void AppendArmoryRewards(List<Thing> rewards, Map map)
        {
            if (rewards == null || map == null)
                return;
            MMT_CollectibleConfigDef cfg = MMT_CollectibleConfigDef.Current;
            if (!PassEdlGate(out int currentTier, cfg.minDropTierIndex))
                return;
            float factor = MMTSettings.Instance != null ? MMTSettings.Instance.collectibleDropChanceFactor : 1f;
            bool relicsOn = MMTSettings.Instance == null || MMTSettings.Instance.relicQuestsEnabled;
            if (Rand.Chance(Mathf.Clamp01(cfg.armoryCollectibleChance * factor)))
            {
                Thing item = RollCollectible(CollectibleSource.AncientArmory, currentTier);
                if (item != null)
                    rewards.Add(item);
            }
            if (relicsOn)
            {
                Thing clue = MakeClue(currentTier, 1f);
                if (clue != null)
                    rewards.Add(clue);
            }
        }
    }
}
