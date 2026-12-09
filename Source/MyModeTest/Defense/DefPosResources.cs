using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>防御位相关 def 与贴图引用（MMT_ 前缀）。</summary>
    [DefOf]
    public static class DefPosDefOf
    {
        public static JobDef MMT_DraftToPosition;
        public static ThingDef MMT_DefPosMote;
        public static KeyBindingDef MMT_DefPosGizmo;
        public static KeyBindingDef MMT_DefPosSelectAll;
        public static KeyBindingDef MMT_DefPosSendAll;
        public static KeyBindingDef MMT_DefPosUndraftAll;

        static DefPosDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(DefPosDefOf));
        }
    }

    /// <summary>防御位按钮贴图（授权自 Defensive Positions，复制于 1.7/Textures/UI/）。</summary>
    [StaticConstructorOnStartup]
    public static class DefPosTextures
    {
        public static readonly Texture2D BasicButton = ContentFinder<Texture2D>.Get("UI/MMT_DefPosButton");
        public static readonly Texture2D BasicButtonActive = ContentFinder<Texture2D>.Get("UI/MMT_DefPosButtonActive");
        public static readonly Texture2D AdvancedButtonAtlas = ContentFinder<Texture2D>.Get("UI/MMT_DefPosAtlas");

        // 4x4 图集：上两行左半=未激活四槽，右半=已激活四槽（与参考 mod UV 布局一致）
        private const int AtlasRows = 4;
        private const float AtlasCell = 1f / AtlasRows;
        private const float TopRow = 1f - AtlasCell;

        public static readonly Rect[] IconUVsInactive =
        {
            new Rect(0f, TopRow, AtlasCell, AtlasCell),
            new Rect(AtlasCell, TopRow, AtlasCell, AtlasCell),
            new Rect(0f, TopRow - AtlasCell, AtlasCell, AtlasCell),
            new Rect(AtlasCell, TopRow - AtlasCell, AtlasCell, AtlasCell)
        };

        public static readonly Rect[] IconUVsActive =
        {
            new Rect(AtlasCell * 2f, TopRow, AtlasCell, AtlasCell),
            new Rect(AtlasCell * 3f, TopRow, AtlasCell, AtlasCell),
            new Rect(AtlasCell * 2f, TopRow - AtlasCell, AtlasCell, AtlasCell),
            new Rect(AtlasCell * 3f, TopRow - AtlasCell, AtlasCell, AtlasCell)
        };
    }
}
