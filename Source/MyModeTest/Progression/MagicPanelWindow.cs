using UnityEngine;
using Verse;

namespace MyModeTest
{
    // 历练天赋树窗口（mmt-mo-magic-panel-design.md §四；2026-12-02 起为唯一入口）：
    // 只含一页「历练天赋树」（TalentTreePanel）；觉醒与否都开这个窗口（不再路由 MO 图鉴），
    // MO 图鉴/亲和树经觉醒后放行的 MO Mana 页签进入（ManaColonistRng）。

    /// <summary>历练天赋树窗口：TalentTreePanel 薄壳宿主。</summary>
    public class Window_MagicPanel : Window
    {
        private readonly TalentTreePanel panel;

        public Window_MagicPanel(Pawn pawn)
        {
            panel = new TalentTreePanel(pawn);
            doCloseX = true;
            closeOnAccept = false;
            closeOnCancel = true;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize
        {
            get { return new Vector2(UI.screenWidth * 0.9f, UI.screenHeight * 0.85f); }
        }

        public override void DoWindowContents(Rect inRect)
        {
            panel.Draw(inRect);
            if (panel.ShouldClose)
            {
                Close();
            }
        }
    }
}
