using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>
    /// 防御位基础按钮（单槽，移植自 Gizmo_DefensivePositionButton）：
    /// 多选同类按钮会合并为一格，ProcessInput 对每个被合并 gizmo 分别触发。
    /// </summary>
    public class Gizmo_DefPosButton : Command_Action
    {
        public bool hasHighPriorityIcon;
        public IDefPosGizmoHandler interactionHandler;
        private List<IDefPosGizmoHandler> groupedHandlers;

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get { return interactionHandler.GetGizmoContextMenuOptions(0, false); }
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms renderParams)
        {
            GizmoResult result = base.GizmoOnGUI(topLeft, maxWidth, renderParams);
            if (result.State == GizmoState.Mouseover)
            {
                groupedHandlers?.ForEach(h => h.OnBasicGizmoHover());
                interactionHandler.OnBasicGizmoHover();
            }
            return result;
        }

        public override void ProcessInput(Event ev)
        {
            CurActivateSound?.PlayOneShotOnCamera();
            interactionHandler.OnBasicGizmoAction();
        }

        public override bool GroupsWith(Gizmo other)
        {
            return other is Gizmo_DefPosButton a && Label == a.Label;
        }

        public override void MergeWith(Gizmo other)
        {
            base.MergeWith(other);
            if (other is Gizmo_DefPosButton a)
            {
                if (groupedHandlers == null)
                    groupedHandlers = new List<IDefPosGizmoHandler>();
                groupedHandlers.Add(a.interactionHandler);
                if (a.hasHighPriorityIcon)
                    icon = a.icon;
            }
        }
    }

    /// <summary>
    /// 高级模式四格面板（移植自 Gizmo_QuadButtonPanel）：
    /// 单张图集 + UV 数组，activeIconMask 按位标记有保存位置的槽位换亮显 UV。
    /// </summary>
    public class Gizmo_DefPosQuadPanel : Command
    {
        private const float ContentPadding = 5f;
        private const float GizmoSize = 75f;
        private const float IconSize = 32f;

        private static readonly Color iconBaseColor = new Color(.5f, .5f, .5f, 1f);
        private static readonly Color iconMouseOverAdd = new Color(.1f, .1f, .1f, 0f);

        // 静态：GizmoOnGUI 只对合并后的第一个 gizmo 调用，ProcessInput 对每个都调用
        private static int hoveredControlIndex;

        public Texture2D atlasTexture;
        public Rect[] iconUVsInactive;
        public Rect[] iconUVsActive;
        public byte activeIconMask;
        public IDefPosGizmoHandler interactionHandler;
        private List<IDefPosGizmoHandler> groupedHandlers;

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                return hoveredControlIndex >= 0
                    ? interactionHandler.GetGizmoContextMenuOptions(hoveredControlIndex, true)
                    : Enumerable.Empty<FloatMenuOption>();
            }
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms _)
        {
            Rect gizmoRect = new Rect(topLeft.x, topLeft.y, GizmoSize, GizmoSize);
            Rect contentRect = gizmoRect.ContractedBy(ContentPadding);
            Widgets.DrawWindowBackground(gizmoRect);
            GizmoState state = GizmoState.Clear;
            hoveredControlIndex = -1;

            for (int i = 0; i < 4; i++)
            {
                Vector2 offset;
                switch (i)
                {
                    case 1:
                        offset = new Vector2(IconSize, 0f);
                        break;
                    case 2:
                        offset = new Vector2(0f, IconSize);
                        break;
                    case 3:
                        offset = new Vector2(IconSize, IconSize);
                        break;
                    default:
                        offset = new Vector2();
                        break;
                }
                Rect iconRect = new Rect(contentRect.x + offset.x, contentRect.y + offset.y,
                    Mathf.Floor(contentRect.width / 2f), Mathf.Floor(contentRect.height / 2f));
                Color iconColor = iconBaseColor;

                TooltipHandler.TipRegion(iconRect, string.Format(defaultDesc, i + 1));
                MouseoverSounds.DoRegion(iconRect, SoundDefOf.Mouseover_Command);
                if (Mouse.IsOver(iconRect))
                {
                    Widgets.DrawHighlight(iconRect);
                    state = GizmoState.Mouseover;
                    iconColor += iconMouseOverAdd;
                    hoveredControlIndex = i;
                    groupedHandlers?.ForEach(h => h.OnAdvancedGizmoHover(i));
                    interactionHandler.OnAdvancedGizmoHover(i);
                }
                if (Widgets.ButtonInvisible(iconRect))
                {
                    hoveredControlIndex = i;
                    switch (Event.current.button)
                    {
                        case 0:
                            state = GizmoState.Interacted;
                            break;
                        case 1:
                            state = GizmoState.OpenedFloatMenu;
                            break;
                    }
                }
                Rect iconUVRect = ((activeIconMask & (1 << i)) != 0 ? iconUVsActive : iconUVsInactive)[i];
                Graphics.DrawTexture(iconRect, atlasTexture, iconUVRect, 0, 0, 0, 0, iconColor);
            }

            DrawHotKeyLabel(gizmoRect);
            if (hotKey != null && hotKey.KeyDownEvent)
            {
                state = GizmoState.Interacted;
                hoveredControlIndex = -1;
                Event.current.Use();
            }
            DrawGizmoLabel(defaultLabel, gizmoRect);
            return state == GizmoState.Clear ? new GizmoResult(GizmoState.Clear) : new GizmoResult(state, Event.current);
        }

        public override float GetWidth(float maxWidth)
        {
            return GizmoSize;
        }

        public override void ProcessInput(Event ev)
        {
            activateSound?.PlayOneShotOnCamera();
            if (hoveredControlIndex >= 0)
                interactionHandler.OnAdvancedGizmoClick(hoveredControlIndex);
            else
                interactionHandler.OnAdvancedGizmoHotkeyDown();
        }

        public override bool GroupsWith(Gizmo other)
        {
            return other is Gizmo_DefPosQuadPanel q && Label == q.Label;
        }

        public override void MergeWith(Gizmo other)
        {
            base.MergeWith(other);
            // 组内任意面板有激活槽位，绘制的面板就亮显对应槽位
            if (other is Gizmo_DefPosQuadPanel q)
            {
                if (groupedHandlers == null)
                    groupedHandlers = new List<IDefPosGizmoHandler>();
                groupedHandlers.Add(q.interactionHandler);
                activeIconMask |= q.activeIconMask;
            }
        }

        private void DrawHotKeyLabel(Rect gizmoRect)
        {
            Rect labelRect = new Rect(gizmoRect.x + ContentPadding, gizmoRect.y + ContentPadding, gizmoRect.width - 10f, 18f);
            KeyCode keyCode = hotKey.MainKey;
            Widgets.Label(labelRect, keyCode.ToStringReadable());
            GizmoGridDrawer.drawnHotKeys.Add(keyCode);
        }

        private void DrawGizmoLabel(string labelText, Rect gizmoRect)
        {
            float labelHeight = Text.CalcHeight(labelText, gizmoRect.width);
            labelHeight -= 2f;
            Rect labelRect = new Rect(gizmoRect.x, gizmoRect.yMax - labelHeight + 12f, gizmoRect.width, labelHeight);
            GUI.DrawTexture(labelRect, TexUI.GrayTextBG);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(labelRect, labelText);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }
    }
}
