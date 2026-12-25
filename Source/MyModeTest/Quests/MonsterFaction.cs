using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 魔物派系标记：PawnKindDef 挂本扩展即由 BossPool.ResolveBossFaction 路由进 MMT_Monster
    /// 隐藏派系（非人类 Boss：元素/机械/建筑/魔物等）。空标记类，派系归属判断走 XML，
    /// C# 零硬编码 defName；其它 mod 可 XPath 给自己单位挂该扩展复用魔物派系。
    /// </summary>
    public class DefModExtension_MMTMonsterFaction : DefModExtension
    {
    }

    /// <summary>
    /// MMT_Monster 派系惰性解析：世界生成 requiredCountAtGameStart=1 保证存在；
    /// 失败返回 null（静默回退 ResolveBossFaction 现有路由，不打断生成）。
    /// 注意原版 FactionDef.permanentEnemy=true 的初始好感是对所有派系 -100（含 NPC 派系），
    /// 与"只对玩家敌对、对其它 NPC 中立"的设计意图不符，故每次取用时幂等校正关系：
    /// 对玩家保持 Hostile，对其它非玩家派系保持 Neutral（已中立时不重复写，开销极小）。
    /// 不跨存档缓存 Faction 实例，避免读档后引用上一个存档的已失效派系对象。
    /// </summary>
    public static class MMTMonsterFaction
    {
        private static FactionDef Def => DefDatabase<FactionDef>.GetNamedSilentFail("MMT_Monster");

        public static Faction Get
        {
            get
            {
                FactionDef def = Def;
                FactionManager fm = Find.FactionManager;
                if (def == null || fm == null)
                    return null;
                Faction fac = fm.FirstFactionOfDef(def);
                if (fac != null)
                    EnsureRelations(fac);
                return fac;
            }
        }

        private static void EnsureRelations(Faction fac)
        {
            Faction player = Faction.OfPlayerSilentFail;
            if (player != null)
            {
                FactionRelation rp = fac.RelationWith(player, true);
                if (rp == null || rp.kind != FactionRelationKind.Hostile)
                {
                    fac.SetRelation(new FactionRelation(player, FactionRelationKind.Hostile)
                    {
                        baseGoodwill = -100,
                    });
                }
            }

            FactionManager fm = Find.FactionManager;
            if (fm == null)
                return;
            foreach (Faction other in fm.AllFactions)
            {
                if (other == null || other == fac || other.IsPlayer)
                    continue;
                FactionRelation r = fac.RelationWith(other, true);
                if (r == null || r.kind != FactionRelationKind.Neutral)
                {
                    // SetRelation 会同时写双方对称关系，消除 Hostile 条目与缺失条目（缺条目原版按敌对处理且打红字）
                    fac.SetRelation(new FactionRelation(other, FactionRelationKind.Neutral)
                    {
                        baseGoodwill = 0,
                    });
                }
            }
        }
    }
}
