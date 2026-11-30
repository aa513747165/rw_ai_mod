using UnityEngine;
using Verse;

namespace MyModeTest
{
    // 魔法面板（mmt-mo-magic-panel-design.md §四，需求 6）：
    // 未觉醒（非法师）态的统一入口——当前只含一页「历练天赋树」（TalentTreePanel）；
    // 法师态面板整体委托给 MO（Window_Grimoire），路由在 CompPawnProgress 的 gizmo 里。

    /// <summary>魔法面板窗口：历练天赋树单页（TalentTreePanel 薄壳宿主）。</summary>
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
