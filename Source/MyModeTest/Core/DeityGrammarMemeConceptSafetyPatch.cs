using HarmonyLib;
using Verse;
using Verse.Grammar;

namespace MyModeTest
{
    /// <summary>
    /// 兜底修复第三方理念（MemeDef）generalRules 漏写 memeConcept 规则时，
    /// 世界生成神明称号报 "Grammar unresolvable. Root 'r_deityType'" / "Failed to resolve text..." 的红字。
    /// 典型案例：Oberonia Aurea 鼠族理念 OA_RK_meme_Friendly / OA_RK_meme_Elite 的 generalRules 只写了
    /// memeAdjective 与 memeCreed，没有 memeConcept，导致 "[god] of [memeConcept]" / "[memeConcept]之[god]"
    /// 在中英文（英文回退同样没有 memeConcept 规则）都无法解析。
    /// 在 GrammarResolver.Resolve 入口用 HasRule 检查（覆盖自定义规则、includes、includesBare），
    /// 仅在完全缺失 memeConcept 时按当前语言向 request.Rules 补入通用概念词，不改动原理念 Def。
    /// </summary>
    [HarmonyPatch(typeof(GrammarResolver), nameof(GrammarResolver.Resolve))]
    public static class DeityGrammarMemeConceptSafetyPatch
    {
        private static readonly string[] FallbackChinese = { "和谐", "秩序", "智慧", "希望", "美德", "繁荣", "信仰" };
        private static readonly string[] FallbackEnglish = { "harmony", "order", "wisdom", "hope", "virtue", "prosperity" };

        public static void Prefix(string rootKeyword, ref GrammarRequest request)
        {
            if (rootKeyword != "r_deityType" || request.HasRule("memeConcept"))
                return;

            string folder = LanguageDatabase.activeLanguage != null ? LanguageDatabase.activeLanguage.folderName : null;
            bool chinese = folder != null && folder.StartsWith("Chinese");
            string[] words = chinese ? FallbackChinese : FallbackEnglish;
            foreach (string word in words)
            {
                request.Rules.Add(new Rule_String("memeConcept", word));
            }
        }
    }
}
