using System;
using System.Collections.Generic;
using System.Reflection;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace Octo.DebugTools
{
    /// <summary>
    /// Marks a setting of a <see cref="CheatPanelSettings"/> asset: it gets a place in the Cheat column at the right of the
    /// Inspector, a box if it can be ticked for the in-game Cheat Panel, a blank if not. Added by <see cref="CheatPanelTickProcessor"/>.
    /// </summary>
    public sealed class CheatPanelTickAttribute : Attribute
    {
        /// <summary>Whether it can be ticked (a float, int or bool), so it gets a box rather than a blank.</summary>
        public readonly bool Tickable;

        public CheatPanelTickAttribute(bool __tickable)
        {
            Tickable = __tickable;
        }
    }

    /// <summary>
    /// Adds <see cref="CheatPanelTickAttribute"/> to every setting of every <see cref="CheatPanelSettings"/> class shown in the
    /// Inspector, so <see cref="CheatPanelTickDrawer"/> gives it its place in the Cheat column. Nothing to add per class or
    /// per field.
    /// </summary>
    public sealed class CheatPanelTickProcessor : OdinAttributeProcessor
    {
        public override bool CanProcessSelfAttributes(InspectorProperty __property)
        {
            return false;
        }

        public override bool CanProcessChildMemberAttributes(InspectorProperty __parentProperty, MemberInfo __member)
        {
            return __member is FieldInfo __field && CheatPanelSettings.IsSettingsField(__field);
        }

        public override void ProcessChildMemberAttributes(InspectorProperty __parentProperty, MemberInfo __member, List<Attribute> __attributes)
        {
            __attributes.Add(new CheatPanelTickAttribute(CheatPanelSettings.CanBeInCheatPanel((FieldInfo)__member)));
        }
    }

    /// <summary>
    /// The Cheat column at the right of a <see cref="CheatPanelSettings"/> asset's settings: past a thin line, a box for each
    /// setting that can be ticked (ticked, it is listed in the in-game Cheat Panel), a blank for the rest, and the word Cheat
    /// over it at the top of each tab. Ticks are saved on the asset, with Undo.
    /// <para>Wrapper priority, as CharacterSettingsTweakDrawer: inside InfoBox and the like, around the field's own drawers.</para>
    /// </summary>
    [DrawerPriority(0, 1, 0)]
    public sealed class CheatPanelTickDrawer : OdinAttributeDrawer<CheatPanelTickAttribute>
    {
        #region [ ===== Constants ===== ]

        /// <summary>How wide the column is: a gap, the line, and the box in the middle of what is left.</summary>
        private const float ColumnWidth = 38f;

        private const float LineInset = 4f;
        private const float BoxSize = 16f;
        private const float HeaderHeight = 16f;

        private static readonly GUIContent BoxContent =
            new GUIContent(string.Empty, "Ticked: listed in the in-game Cheat Panel (F1, or L2 + d-pad down + X). The panel " +
                                         "works out its range from what it is when the game starts.");

        private static readonly GUIContent HeaderContent =
            new GUIContent("Cheat", "Ticked settings are listed in the in-game Cheat Panel (F1, or L2 + d-pad down + X).");

        private static GUIStyle _headerStyle;

        private static Color LineColour => EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.18f);

        #endregion

        #region [ ===== Drawing ===== ]

        protected override void DrawPropertyLayout(GUIContent __label)
        {
            List<CheatPanelSettings> __targets = Targets();
            if (__targets.Count == 0)
            {
                CallNextDrawer(__label);
                return;
            }

            if (StartsItsTab()) DrawHeader();

            Rect __row = EditorGUILayout.BeginHorizontal();

            EditorGUILayout.BeginVertical();
            CallNextDrawer(__label);
            EditorGUILayout.EndVertical();

            // One line high, never stretched: a column that asked to grow (ExpandHeight) was given its whole maximum by
            // the Inspector, and an asset's settings were laid out 700,000 px tall, blank on screen.
            Rect __column = GUILayoutUtility.GetRect(ColumnWidth, ColumnWidth, EditorGUIUtility.singleLineHeight,
                EditorGUIUtility.singleLineHeight, GUILayout.Width(ColumnWidth));

            // As tall as the row (a field of several lines included), and down past the gap under it, so the rows' lines
            // join into one. The row's rect is only right on Repaint, which is the only time it is drawn.
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(__column.x + LineInset, __row.y - 1f, 1f, __row.height + 3f), LineColour);

            if (Attribute.Tickable) DrawBox(__column, __targets);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawBox(Rect __column, List<CheatPanelSettings> __targets)
        {
            string __fieldName = Property.Name;
            bool __ticked = __targets[0].IsInCheatPanel(__fieldName);
            bool __mixed = __targets.Exists(__target => __target.IsInCheatPanel(__fieldName) != __ticked);

            float __left = __column.x + LineInset + 1f;
            var __box = new Rect(__left + (__column.xMax - __left - BoxSize) * 0.5f,
                __column.y + (EditorGUIUtility.singleLineHeight - BoxSize) * 0.5f, BoxSize, BoxSize);

            GUI.Label(__box, BoxContent);
            EditorGUI.showMixedValue = __mixed;
            bool __now = EditorGUI.Toggle(__box, __ticked);
            EditorGUI.showMixedValue = false;

            if (__now != __ticked) SetTicked(__targets, __fieldName, __now);
        }

        /// <summary>The word Cheat over the column, with the line coming down from it.</summary>
        private static void DrawHeader()
        {
            if (_headerStyle == null)
                _headerStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.LowerCenter };

            Rect __row = GUILayoutUtility.GetRect(0f, 100000f, HeaderHeight, HeaderHeight, GUILayout.ExpandWidth(true));
            var __over = new Rect(__row.xMax - ColumnWidth + LineInset, __row.y, ColumnWidth - LineInset, __row.height);
            GUI.Label(__over, HeaderContent, _headerStyle);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Whether this is the first setting of its tab (or of the whole asset, if it has no tabs) to have a place in the
        /// column: the one the word Cheat goes over.
        /// </summary>
        private bool StartsItsTab()
        {
            InspectorProperty __scope = null;
            for (InspectorProperty __up = Property.Parent; __up != null; __up = __up.Parent)
            {
                if (__up.Parent != null && __up.Parent.GetAttribute<TabGroupAttribute>() != null)
                {
                    __scope = __up;
                    break;
                }
            }

            if (__scope == null) __scope = Property.Tree.RootProperty;
            return __scope != null && FirstInColumn(__scope) == Property;
        }

        /// <summary>The first property under <paramref name="__parent"/>, in drawing order, that has a place in the column.</summary>
        private static InspectorProperty FirstInColumn(InspectorProperty __parent)
        {
            foreach (InspectorProperty __child in __parent.Children)
            {
                if (__child.GetAttribute<CheatPanelTickAttribute>() != null) return __child;

                if (__child.Info.PropertyType == PropertyType.Group)
                {
                    InspectorProperty __inside = FirstInColumn(__child);
                    if (__inside != null) return __inside;
                }
            }

            return null;
        }

        /// <summary>Ticks or unticks it on every asset being shown.</summary>
        private static void SetTicked(List<CheatPanelSettings> __targets, string __fieldName, bool __ticked)
        {
            Undo.RecordObjects(__targets.ToArray(), __ticked ? "Tick For The Cheat Panel" : "Untick For The Cheat Panel");

            foreach (CheatPanelSettings __target in __targets)
            {
                __target.SetInCheatPanel(__fieldName, __ticked);
                EditorUtility.SetDirty(__target);
            }
        }

        private List<CheatPanelSettings> Targets()
        {
            var __targets = new List<CheatPanelSettings>();
            foreach (object __target in Property.Tree.WeakTargets)
            {
                if (__target is CheatPanelSettings __settings && __settings != null) __targets.Add(__settings);
            }

            return __targets;
        }

        #endregion
    }
}
